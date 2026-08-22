using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

public class PipelineManager : MonoBehaviour
{
    public NemotronStreamer asrStreamer;
    public DeepSeekManager llmManager;
    public OmniVoiceStreamer ttsStreamer;
    public SerpManager serpManager;
    public FandomScraper fandomScraper;
    public TelevisionDisplay televisionDisplay;

    public Animator animator;

    private struct DialogueItem
    {
        public string text;
        public string animationTrigger;
    }

    private bool isProcessingDialogue = false;
    private Queue<DialogueItem> dialogueQueue = new Queue<DialogueItem>();

    void OnEnable()
    {
        if (asrStreamer != null)
        {
            asrStreamer.OnTranscriptionComplete += HandleTranscription;
        }
        if (llmManager != null)
        {
            llmManager.OnDialogueReady += HandleLLMDialogue;
            llmManager.OnSearchRequested += HandleSearchRequest;
            llmManager.OnScrapeRequested += HandleScrapeRequest;
            llmManager.OnScraperRefactorRequested += HandleScraperRefactorRequest;
        }
        if (serpManager != null)
        {
            serpManager.OnSerpComplete += HandleSerpResults;
        }
        if (fandomScraper != null)
        {
            fandomScraper.OnScrapeComplete += HandleScrapeResults;
            fandomScraper.OnScraperRefactorComplete += HandleSelfHealComplete;
            fandomScraper.OnScraperRefactorError += HandleSelfHealError;
        }
    }

    void OnDisable()
    {
        if (asrStreamer != null)
        {
            asrStreamer.OnTranscriptionComplete -= HandleTranscription;
        }
        if (llmManager != null)
        {
            llmManager.OnDialogueReady -= HandleLLMDialogue;
            llmManager.OnSearchRequested -= HandleSearchRequest;
            llmManager.OnScrapeRequested -= HandleScrapeRequest;
            llmManager.OnScraperRefactorRequested -= HandleScraperRefactorRequest;
        }
        if (serpManager != null)
        {
            serpManager.OnSerpComplete -= HandleSerpResults;
        }
        if (fandomScraper != null)
        {
            fandomScraper.OnScrapeComplete -= HandleScrapeResults;
            fandomScraper.OnScraperRefactorComplete -= HandleSelfHealComplete;
            fandomScraper.OnScraperRefactorError -= HandleSelfHealError;
        }
    }

    private void HandleTranscription(string text)
    {
        llmManager.AskLLM(text);
    }

    private async void HandleLLMDialogue(string text, string animationTrigger)
    {
        dialogueQueue.Enqueue(new DialogueItem
        {
            text = text,
            animationTrigger = animationTrigger
        });

        if (isProcessingDialogue) return;

        isProcessingDialogue = true;
        while (dialogueQueue.Count > 0)
        {
            DialogueItem nextItem = dialogueQueue.Dequeue();
            await ttsStreamer.WaitForSpeechToEndAsync();

            ttsStreamer.Speak(nextItem.text);
            await Task.Delay(1800);
            if (animator != null && !string.IsNullOrWhiteSpace(nextItem.animationTrigger))
            {
                animator.SetTrigger(nextItem.animationTrigger);
            }
        }
        isProcessingDialogue = false;
    }

    private void HandleSearchRequest(string keyword)
    {
        serpManager.SearchFandom(keyword);
    }

    private void HandleScrapeRequest(string url)
    {
        fandomScraper.FetchLore(url);
    }


    [Serializable]
    private class SerpResultsWrapper
    {
        public SerpManager.OrganicResult[] results;

    }
    private void HandleSerpResults(SerpManager.OrganicResult[] results)
    {
        var wrapper = new SerpResultsWrapper { results = results };
        string jsonPayload = JsonUtility.ToJson(wrapper);
        llmManager.InjectToolResult("Web Search", jsonPayload);
    }

    private void HandleScrapeResults(FandomScraper.FandomLoreData data)
    {
        if (!string.IsNullOrEmpty(data.lore_content))
        {
            data.lore_content = ClampToApproxTokens(data.lore_content, 600);
        }
        llmManager.InjectToolResult("Scrape", JsonUtility.ToJson(data));
        televisionDisplay.LoadAndDisplayImageUrl(data.image_url);
    }

    private string ClampToApproxTokens(string text, int targetTokens)
    {
        int maxCharacters = targetTokens * 4;
        if (text.Length <= maxCharacters) return text;

        string truncated = text[..maxCharacters];
        int lastSpace = truncated.LastIndexOf(' ');
        if (lastSpace > maxCharacters - 50 && lastSpace > 0)
        {
            truncated = truncated[..lastSpace];
        }
        return truncated + "...";
    }

    private void HandleScraperRefactorRequest(string instructions)
    {
        fandomScraper.StartScraperRefactor(instructions);
    }

    private void HandleSelfHealComplete(string status)
    {
        llmManager.InjectToolResult("SCRAPER_REFACTOR", $"Scraper Refactor was successful.\nMessage: {status}");
    }

    private void HandleSelfHealError(string err)
    {
        llmManager.InjectToolResult("SCRAPER_REFACTOR", $"Scraper Refactor failed.\nMessage: {err}");
    }
}
