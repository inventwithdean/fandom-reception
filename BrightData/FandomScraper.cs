using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class FandomScraper : MonoBehaviour
{
    [Header("Bright Data Config")]
    [SerializeField] private string apiToken;
    [SerializeField] private string collectorId = "c_mszncsvv1nq84avwd1";

    private HttpClient httpClient;

    // Delegates & Events
    public delegate void ScrapeCompleteHandler(FandomLoreData data);
    public event ScrapeCompleteHandler OnScrapeComplete;

    public delegate void ScrapeErrorHandler(string errorMessage);
    public event ScrapeErrorHandler OnScrapeError;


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

    void Start()
    {
        httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiToken}");

        // _ = FetchLore("https://supernatural.fandom.com/wiki/Dean_Winchester");
    }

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
                Debug.Log("Successfully fetched and parsed lore!");
                // Debug.Log(parsedData.items[0].lore_content);
                Debug.Log(parsedData.items[0].image_url);
                // Debug.Log(parsedData.items[0].top_links);
                OnScrapeComplete?.Invoke(parsedData.items[0]);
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

        int maxRetries = 15; // 15 seconds max wait to prevent infinite loops
        int attempts = 0;

        while (attempts < maxRetries)
        {
            attempts++;
            using (var response = await httpClient.GetAsync(pollUrl))
            {
                if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
                {
                    Debug.Log($"Processing... (Attempt {attempts})");
                    await Task.Delay(1000);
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

    void OnDestroy()
    {
        httpClient?.Dispose();
    }

}
