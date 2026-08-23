using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class FandomScraper : MonoBehaviour
{
    private string apiToken;
    // [SerializeField] private string collectorId = "c_mszncsvv1nq84avwd1";
    private string collectorId;

    private HttpClient httpClient;

    #region Events & Delegates
    public delegate void ScrapeCompleteHandler(FandomLoreData data);
    public event ScrapeCompleteHandler OnScrapeComplete;

    public delegate void ScrapeErrorHandler(string errorMessage);
    public event ScrapeErrorHandler OnScrapeError;


    public event Action<string> OnScraperRefactorProgress;
    public event Action<string> OnScraperRefactorComplete;
    public event Action<string> OnScraperRefactorError;
    #endregion

    [Serializable]
    private class TriggerRequest
    {
        public string url;
    }

    [Serializable]
    private class TriggerResponse
    {
        public string response_id;
    }

    [Serializable]
    public class FandomLink
    {
        public string link_text;
        public string link_url;
    }

    [Serializable]
    public class FandomLoreData
    {
        public string lore_content;
        public string image_url;
        public FandomLink[] top_links;
    }

    [Serializable]
    private class ArrayWrapper<T>
    {
        public T[] items;
    }

    [Serializable]
    private class ResumeJobPayload
    {
        public bool message = true;
        public bool auto_save = true;
    }

    void Start()
    {
        apiToken = Environment.GetEnvironmentVariable("BRIGHTDATA_API_KEY");
        collectorId = Environment.GetEnvironmentVariable("BRIGHTDATA_COLLECTOR_ID");
        
        httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiToken}");

        // _ = FetchLore("https://supernatural.fandom.com/wiki/Dean_Winchester");
    }

    #region Scrape Workflow
    public void FetchLore(string targetUrl)
    {
        Debug.Log($"Initiating <color=yellow>Scrape</color> for: {targetUrl}");
        _ = ExecuteScrapePipelineAsync(targetUrl);
    }

    private async Task ExecuteScrapePipelineAsync(string targetUrl)
    {
        try
        {
            string responseId = await TriggerImmediateAsync(targetUrl);
            if (string.IsNullOrEmpty(responseId))
            {
                OnScrapeError?.Invoke("Failed to get a valid response_id from Bright Data.");
                return;
            }

            string jsonResult = await PollForResultAsync(responseId);
            if (string.IsNullOrEmpty(jsonResult))
            {
                OnScrapeError?.Invoke("Polling timed out or failed to retrieve data.");
                return;
            }
            string wrappedJson = $"{{\"items\": {jsonResult}}}";
            var parsedData = JsonUtility.FromJson<ArrayWrapper<FandomLoreData>>(wrappedJson);

            if (parsedData != null && parsedData.items != null && parsedData.items.Length > 0)
            {
                var loreData = parsedData.items[0];
                Debug.Log($"<color=cyan><b>Found {loreData.top_links.Length} Fandom links inside the page.</b></color>");
                string originalLore = loreData.lore_content;

                int maxLogLength = 250;
                if (!string.IsNullOrEmpty(loreData.lore_content) && loreData.lore_content.Length > maxLogLength)
                {
                    loreData.lore_content = loreData.lore_content.Substring(0, maxLogLength) + "...[TRUNCATED FOR CONSOLE LOG]";
                }

                string prettyJson = JsonUtility.ToJson(loreData, true);
                Debug.Log($"<color=green><b>Structured Output:</b></color>\n{prettyJson}");

                // Debug.Log(parsedData.items[0].lore_content);
                Debug.Log(parsedData.items[0].image_url);
                loreData.lore_content = originalLore;
                // Debug.Log(parsedData.items[0].top_links);
                OnScrapeComplete?.Invoke(loreData);
            }
            else
            {
                OnScrapeError?.Invoke("Scrape completed, but no records were returned.");
            }
        }
        catch (Exception e)
        {
            OnScrapeError?.Invoke($"Scraper pipeline crashed: {e.Message}");
        }
    }

    private async Task<string> TriggerImmediateAsync(string url)
    {
        string triggerUrl = $"https://api.brightdata.com/dca/trigger_immediate?collector={collectorId}";

        var requestObj = new TriggerRequest { url = url };
        string jsonBody = JsonUtility.ToJson(requestObj);
        var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        using (var response = await httpClient.PostAsync(triggerUrl, content))
        {
            response.EnsureSuccessStatusCode();
            string responseString = await response.Content.ReadAsStringAsync();
            var triggerRes = JsonUtility.FromJson<TriggerResponse>(responseString);
            return triggerRes?.response_id;
        }
    }

    private async Task<string> PollForResultAsync(string responseId)
    {
        string pollUrl = $"https://api.brightdata.com/dca/get_result?response_id={responseId}";

        int maxRetries = 15;
        int attempts = 0;

        while (attempts < maxRetries)
        {
            attempts++;
            using (var response = await httpClient.GetAsync(pollUrl))
            {
                if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
                {
                    Debug.Log($"Processing... (Attempt {attempts})");
                    await Task.Delay(1000); // Wait 1 second each time, 15 total.
                    continue;
                }

                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadAsStringAsync();
                }

                throw new Exception($"Unexpected status code during polling: {response.StatusCode}");
            }
        }
        return null;
    }
    #endregion

    #region Scraper Refactor Workflow
    public void StartScraperRefactor(string prompt = "Fix selector issues")
    {
        Debug.Log($"<color=cyan>Starting Scraper Refactor pipeline for collector {collectorId}...</color>");
        _ = ExecuteScraperRefactorPipelineAsync(prompt);
    }

    private async Task ExecuteScraperRefactorPipelineAsync(string prompt)
    {
        try
        {
            // Trigger Refactor Template
            string triggerUrl = $"https://api.brightdata.com/dca/collectors/{collectorId}/refactor_template";
            var triggerJson = $@"{{
                ""prompt"": ""{prompt}""
            }}";
            var triggerContent = new StringContent(triggerJson, Encoding.UTF8, "application/json");
            using (var response = await httpClient.PostAsync(triggerUrl, triggerContent))
            {
                if (!response.IsSuccessStatusCode)
                {
                    string errorBody = await response.Content.ReadAsStringAsync();
                    throw new Exception($"Trigger API Rejected (400): {errorBody}");
                }
                Debug.Log("<color=cyan>Scraper Refactor job initiated successfully.</color>");
            }

            // Poll Progress
            string progressUrl = $"https://api.brightdata.com/dca/collectors/{collectorId}/refactor_template/progress";
            int maxAttempts = 30;
            int attempt = 0;
            bool reachedPendingAnswer = false;

            while (attempt < maxAttempts)
            {
                attempt++;
                // 30 seconds delay each time, so we only wait 15 minutes. BrightData suggests 5-10 minutes.
                // DeepSeek will keep talking with the user, so this is fine!
                await Task.Delay(30 * 1000);
                using (var progressRes = await httpClient.GetAsync(progressUrl))
                {
                    progressRes.EnsureSuccessStatusCode();
                    string progressJson = await progressRes.Content.ReadAsStringAsync();
                    OnScraperRefactorProgress?.Invoke(progressJson);
                    Debug.Log($"Scraper Refactor Progress (Attempt {attempt}): {progressJson}");
                    if (progressJson.Contains("pending_answer") || progressJson.Contains("ready"))
                    {
                        reachedPendingAnswer = true;
                        break;
                    }
                }
            }

            // Approve & Autosave Job
            if (reachedPendingAnswer)
            {
                Debug.Log("<color=green>Approval required: Sending resume/auto-save request...</color>");
                string resumeUrl = $"https://api.brightdata.com/dca/collectors/{collectorId}/resume_automation_job";
                var resumeBody = new ResumeJobPayload { message = true, auto_save = true };
                string resumeJson = JsonUtility.ToJson(resumeBody);
                var resumeContent = new StringContent(resumeJson, Encoding.UTF8, "application/json");

                using (var resumeRes = await httpClient.PostAsync(resumeUrl, resumeContent))
                {
                    resumeRes.EnsureSuccessStatusCode();
                    Debug.Log("<color=lime>Scraper Refactor approved and saved successfully!</color>");
                    OnScraperRefactorComplete?.Invoke("Scraper Refactor changes successfully applied and saved.");
                }

            }
            else
            {
                OnScraperRefactorError?.Invoke("Scraper Refactor timed out before reaching approval state.");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"Scraper Refactor failed: {e.Message}");
            OnScraperRefactorError?.Invoke($"Scraper Refactor failed: {e.Message}");
        }
    }

    #endregion

    void OnDestroy()
    {
        httpClient?.Dispose();
    }

}
