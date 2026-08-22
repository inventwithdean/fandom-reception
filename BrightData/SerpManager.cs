using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public class SerpManager : MonoBehaviour
{
    [Header("Bright Data Config")]
    [SerializeField] private string apiToken = "97cd21b3-a18a-4f62-986b-d324917307df"; // Revoked API. Use your own.
    [SerializeField] private string zoneName = "serp_api_reception_fandom";
    private HttpClient httpClient;

    public delegate void SerpCompleteHandler(OrganicResult[] results);
    public event SerpCompleteHandler OnSerpComplete;

    public delegate void SerpErrorHandler(string error);
    public event SerpErrorHandler OnSerpError;


    [Serializable]
    public class BrightDataResponse
    {
        public string body; // The escaped JSON string is inside here.
    }


    [Serializable]
    public class SerpResponse
    {
        public OrganicResult[] organic;
    }

    [Serializable]
    public class OrganicResult
    {
        public string link;
        public string title;
        public string description;
        public int global_rank;
    }


    void Start()
    {
        httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiToken}");

        // SearchFandom("Supernatural Dean");
    }

    public void SearchFandom(string keyword)
    {
        Debug.Log($"Initiating <color=yellow>Search</color> for: {keyword} fandom");
        _ = ExecuteFandomSearchAsync(keyword);
    }

    public async Task<string> ExecuteFandomSearchAsync(string keyword)
    {
        string requestUrl = "https://api.brightdata.com/request";
        string encodedQuery = Uri.EscapeDataString($"{keyword} fandom");

        string jsonBody = $@"{{
            ""zone"": ""{zoneName}"",
            ""url"": ""https://www.google.com/search?q={encodedQuery}&"",
            ""format"": ""json"",
            ""data_format"": ""parsed_light""
        }}";

        var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

        try
        {
            using (var response = await httpClient.PostAsync(requestUrl, content))
            {
                response.EnsureSuccessStatusCode();
                string jsonResult = await response.Content.ReadAsStringAsync();

                var outerData = JsonUtility.FromJson<BrightDataResponse>(jsonResult);
                if (outerData != null && !string.IsNullOrEmpty(outerData.body))
                {
                    var parsedData = JsonUtility.FromJson<SerpResponse>(outerData.body);

                    if (parsedData != null && parsedData.organic != null && parsedData.organic.Length > 0)
                    {
                        Debug.Log($"<color=green>Top Result:</color> {parsedData.organic[0].title}");
                        OnSerpComplete?.Invoke(parsedData.organic);
                    }
                    else
                    {
                        Debug.Log("Search completed, but no organic results were found!");
                        OnSerpError?.Invoke("Search completed, but no organic results were found!");
                    }
                }
                else
                {
                    Debug.LogError("Failed to find the 'body' string in the Bright Data response.");
                    OnSerpError?.Invoke("Invalid API response structure.");
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"SERP Search Failed: {e.Message}");
            OnSerpError?.Invoke($"SERP Search Failed: {e.Message}");
        }
        return null;
    }

    void OnDestroy()
    {
        httpClient?.Dispose();
    }

}
