using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class DeepSeekManager : MonoBehaviour
{
    [Header("API Settings")]
    [SerializeField] private string apiKey = "sk-96f1664cc7c84b36a951e082ce0ed459"; // Revoked API. Use your own.
    public string apiUrl = "https://api.deepseek.com/chat/completions";
    public string modelName = "deepseek-v4-flash";

    // [Header("System Prompt")]
    // [TextArea(3, 10)]
    private string systemPrompt =
    @"You are an interactive female receptionist in a modern lounge.
Always respond ONLY with a single valid JSON object containing these exact fields.
{
    ""dialogue"": ""(string) What you say out loud to maintaing conversation."",
    ""animation"": ""(optional string) Emotional state. Choose ONE: 'Agreeing', 'Surprised', 'Excited' or 'Blushing'. Leave empty if neutral."",
    ""web_search"": ""(optional string) Keyword query if you need to search for anything available on fandom"",
    ""scrape_target_url"": ""(optional string) Direct URL if you want the content of the page and further related links to explore."",
    ""refactor_scraper"": ""(optional string) String like 'fix the selectors' or 'change the number of returned links from 5 to 15', so the scrape agent can update the scraper. Use very carefully and rarely.""
}
When you're using web_search or scrape_target_url, tell the user that you're looking it up, or searching, or ask them for just a moment. Be very short in your dialogues when you're using the tools.
If you use self_heal tool, don't use web_search or scrape_target_url tool until self healing is done or fails. You will get notified in both cases.
If the results the scraper returns are broken (like html getting included in content), you can heal the scraper by sending 'fix the selectors' or something in refactor_scraper.
And don't use web_search or scrape_target_url until the heal finishes or fails. You'd be notified in both cases.
If you want to update the scraper, for e.g. if you want it to return 10 links instead of 5, you can send the appropriate instructions to it.
Keep using the old web tools in this case, you'd be notified when the new one is live.
The results of your web_search or scrape_target_url will be appended in next call, and you just have to maintain the conversation naturally.
Keep dialogue natural, engaging, and lively.";


    #region Events & Delegates
    // Dialogue and Animation are now passed together!
    public event Action<string, string> OnDialogueReady;
    public event Action<string> OnSearchRequested;
    public event Action<string> OnScrapeRequested;
    public event Action<string> OnScraperRefactorRequested;
    #endregion

    private HttpClient httpClient;
    private List<Message> chatHistory = new List<Message>();
    private bool isRequestPending = false;

    private readonly ConcurrentQueue<Action> mainThreadActions = new ConcurrentQueue<Action>();

    #region JSON Data Structures

    [Serializable]
    public class StructuredResponse
    {
        public string dialogue;
        public string animation;
        public string web_search;
        public string scrape_target_url;
        public string refactor_scraper;
    }

    [Serializable]
    public class Message
    {
        public string role;
        public string content;
    }

    [Serializable]
    public class Thinking
    {
        public string type = "enabled";
    }

    [Serializable]
    public class ResponseFormat
    {
        public string type = "json_object";
    }

    [Serializable]
    public class ChatCompletionRequest
    {
        public string model;
        public List<Message> messages;
        public Thinking thinking;
        public ResponseFormat response_format;
        public string reasoning_effort;
        public bool stream;
    }


    [Serializable]
    public class Choice
    {
        public Message message;
    }

    [Serializable]
    public class ChatCompletionResponse
    {
        public List<Choice> choices;
    }
    #endregion

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");

        chatHistory.Add(new Message
        {
            role = "system",
            content = systemPrompt
        });
    }


    void Update()
    {
        while (mainThreadActions.TryDequeue(out var action))
        {
            action?.Invoke();
        }
    }


    public async void AskLLM(string userInput)
    {
        if (string.IsNullOrWhiteSpace(userInput)) return;
        chatHistory.Add(new Message { role = "user", content = userInput });
        await SendChatCompletionAsync();
    }

    public async void InjectToolResult(string toolType, string resultJson)
    {
        if (string.IsNullOrWhiteSpace(resultJson)) return;
        string contextPrompt = $"[SYSTEM TOOL CONTEXT: {toolType}]\nHere is the result:\n{resultJson}\n\n";
        Debug.Log($"<color=lime>Tool Context Injected:</color> {contextPrompt}");
        chatHistory.Add(new Message { role = "user", content = contextPrompt });
        await SendChatCompletionAsync();
    }

    private async Task SendChatCompletionAsync()
    {
        if (isRequestPending)
        {
            Debug.Log("DeepSeek request already in flight. Waiting...");
        }

        isRequestPending = true;

        var requestData = new ChatCompletionRequest
        {
            model = modelName,
            messages = chatHistory,
            thinking = new Thinking { type = "enabled" },
            response_format = new ResponseFormat { type = "json_object" },
            reasoning_effort = "low",
            stream = false,
        };

        string jsonPayload = JsonUtility.ToJson(requestData);
        var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

        try
        {
            var response = await httpClient.PostAsync(apiUrl, content);
            response.EnsureSuccessStatusCode();

            string responseString = await response.Content.ReadAsStringAsync();
            var responseObject = JsonUtility.FromJson<ChatCompletionResponse>(responseString);
            if (responseObject?.choices != null && responseObject.choices.Count > 0)
            {
                string rawAiContent = responseObject.choices[0].message.content;
                Debug.Log($"<color=yellow>Raw AI Response:</color> {rawAiContent}");
                chatHistory.Add(new Message { role = "assistant", content = rawAiContent });

                ProcessStructuredOutput(rawAiContent);
            }

        }
        catch (Exception e)
        {
            Debug.LogError($"LLM API ERROR: {e.Message}");
        }
        finally
        {
            isRequestPending = false;
        }
    }

    private void ProcessStructuredOutput(string rawText)
    {
        try
        {
            StructuredResponse parsed = JsonUtility.FromJson<StructuredResponse>(rawText.Trim());

            if (parsed == null)
            {
                OnDialogueReady?.Invoke("Uhh... Something went wrong! I have no idea why.", null);
                return;
            }

            Debug.Log($"<color=magenta>She:</color> {parsed.dialogue}");

            mainThreadActions.Enqueue(() =>
            {
                if (!string.IsNullOrWhiteSpace(parsed.dialogue))
                {
                    OnDialogueReady?.Invoke(parsed.dialogue, parsed.animation);
                }
                if (!string.IsNullOrWhiteSpace(parsed.web_search))
                {
                    // Debug.Log($"<color=orange>Triggering Search:</color> {parsed.web_search}");
                    OnSearchRequested?.Invoke(parsed.web_search);
                }
                if (!string.IsNullOrWhiteSpace(parsed.scrape_target_url))
                {
                    OnScrapeRequested?.Invoke(parsed.scrape_target_url);
                }
                if (!string.IsNullOrWhiteSpace(parsed.refactor_scraper))
                {
                    Debug.Log("<color=cyan>DeepSeek triggered Scraper Refactoring flow!</color>");
                    OnScraperRefactorRequested?.Invoke(parsed.refactor_scraper);
                }
            });

        }
        catch (Exception e)
        {
            Debug.LogError($"JSON parse error: {e.Message}");
            OnDialogueReady?.Invoke("Uhh... Something went really wrong! I have absolutely no clue about what happened.", null);
        }
    }

    private void OnDestroy()
    {
        httpClient?.Dispose();
    }
}
