using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class TelevisionDisplay : MonoBehaviour
{
    public RawImage screenRawImage;

    public Texture2D standbyTexture;
    private Texture2D currentLoadedTexture;

    private string pendingImageToLoad = null;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (standbyTexture != null)
        {
            ApplyTexture(standbyTexture);
        }
        // LoadAndDisplayImageUrl("https://static.wikia.nocookie.net/supernatural/images/d/da/Gimme_Shelter_12.jpg");
    }


    public void LoadAndDisplayImageUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            Debug.Log("Provided image URL was empty.");
            return;
        }
        pendingImageToLoad = url;
    }

    private IEnumerator DownloadAndApplyTextureRoutine(string url)
    {
        Debug.Log($"<color=yellow>Television:</color>Trying to download and apply: {url}");
        // 1. Fandom CDN URL Sanitization & Format Forcing
        if (url.Contains("wikia.nocookie.net"))
        {
            int queryIndex = url.IndexOf('?');
            if (queryIndex != -1) url = url.Substring(0, queryIndex);

            int revIndex = url.IndexOf("/revision");
            if (revIndex != -1) url = url.Substring(0, revIndex);

            url += "/revision/latest?format=original";
        }

        using (UnityWebRequest uwr = UnityWebRequest.Get(url))
        {
            // 2. The Safari 11 Spoof to bypass WebP and Bot Blockers
            uwr.SetRequestHeader("User-Agent", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_13_6) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/11.1.2 Safari/605.1.15");
            uwr.SetRequestHeader("Accept", "image/jpeg, image/png");

            yield return uwr.SendWebRequest();

            if (uwr.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[Television] Image download failed: {uwr.error}\nURL: {url}");
                yield break;
            }

            // 3. Raw byte extraction and texture injection
            byte[] imageBytes = uwr.downloadHandler.data;
            Texture2D newTexture = new Texture2D(2, 2);

            bool isLoaded = newTexture.LoadImage(imageBytes);

            if (!isLoaded)
            {
                Debug.LogError("[Television] Failed to parse image bytes. CDN is being hostile.");
                Destroy(newTexture);
                yield break;
            }

            // Clean up the old dynamically generated texture from VRAM
            if (currentLoadedTexture != null && currentLoadedTexture != standbyTexture)
            {
                Destroy(currentLoadedTexture);
            }

            currentLoadedTexture = newTexture;
            ApplyTexture(currentLoadedTexture);

            Debug.Log("<color=lime>[Television]:</color> Image loaded and fitted perfectly on UI Canvas!");
        }
    }


    private void ApplyTexture(Texture2D tex)
    {
        if (screenRawImage == null)
        {
            Debug.LogError("[Television] RawImage is not assigned in the inspector!");
            return;
        }

        // Apply texture to the UI element
        screenRawImage.texture = tex;

        // Let Unity's UI system handle the perfect pillarbox/letterbox scaling
        AspectRatioFitter fitter = screenRawImage.gameObject.GetComponent<AspectRatioFitter>();
        if (fitter == null) fitter = screenRawImage.gameObject.AddComponent<AspectRatioFitter>();

        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)tex.width / tex.height;
    }

    public void ClearScreen()
    {
        if (standbyTexture != null)
        {
            ApplyTexture(standbyTexture);
        }
        else if (screenRawImage != null)
        {
            screenRawImage.texture = null;
        }
    }

    void Update()
    {
        if (pendingImageToLoad != null)
        {
            StartCoroutine(DownloadAndApplyTextureRoutine(pendingImageToLoad));
            pendingImageToLoad = null;
        }
    }

    void OnDestroy()
    {
        if (currentLoadedTexture != null && currentLoadedTexture != standbyTexture)
        {
            Destroy(currentLoadedTexture);
        }
    }
}
