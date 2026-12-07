using System;
using System.Collections;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Serialization;

/// <summary>
/// Fetches URLs from the Stash API using versioned HMAC auth (set App ID + ingress secret in the Inspector).
/// Intended for sample usage only. For production, always generate Stash URLs securely on your backend.
/// See https://docs.stash.gg/guides/get-started/stash-api-keys/overview
/// </summary>
public class StashLinkGenerator : MonoBehaviour
{
    #region API Calls

    private const string API_BASE_TEST = "https://test-api.stash.gg";
    private const string API_BASE_PROD = "https://api.stash.gg";
    private const string QUICK_PAY_PATH = "/sdk/server/checkout_links/generate_quick_pay_url";
    private const string AUTHENTICATED_URL_PATH = "/sdk/server/generate_url";

    [Tooltip("App ID from Studio → Project Settings → App details")]
    [SerializeField] private string appId = "YOUR_APP_ID";

    [FormerlySerializedAs("apiKey")]
    [Tooltip("Ingress API secret (base64) from Studio → Project Settings → API Secrets")]
    [SerializeField] private string ingressApiKey = "YOUR_INGRESS_API_KEY";

    [Tooltip("Use the production API (api.stash.gg) instead of the test API (test-api.stash.gg)")]
    [SerializeField] private bool production = false;

    [Tooltip("Player id sent in generated links")]
    [SerializeField] private string userId = "test_user_id";

    /// <summary>Editable at runtime so the sample UI can switch credentials without rebuilding.</summary>
    public string AppId { get => appId; set => appId = value; }
    public string IngressApiKey { get => ingressApiKey; set => ingressApiKey = value; }
    public bool Production { get => production; set => production = value; }
    public string UserId { get => userId; set => userId = value; }

    private string ApiBase => production ? API_BASE_PROD : API_BASE_TEST;

    /// <summary>Request a quick pay checkout URL for a test item. See https://docs.stash.gg/api/server-quickpay/GenerateQuickPayUrl for reference.</summary>
    public void RequestCheckoutUrl(Action<string> onUrl, Action<string> onError)
    {
        RequestCheckoutUrl("test_item_id", "Test Item", "A description of the test item", "0.99", null, null, onUrl, onError);
    }

    /// <summary>Request a quick pay checkout URL for one item, as the Shop tab does for its products.</summary>
    /// <param name="pricePerItem">Price in USD as a decimal string, for example "4.99".</param>
    /// <param name="platform">"IOS" or "ANDROID"; null uses the platform the app runs on.</param>
    /// <param name="playerId">Player id sent with the link; null uses <see cref="UserId"/>.</param>
    public void RequestCheckoutUrl(string itemId, string itemName, string description, string pricePerItem,
        string platform, string playerId, Action<string> onUrl, Action<string> onError)
    {
        var item = new QuickPayItem
        {
            id = itemId,
            pricePerItem = pricePerItem,
            quantity = 1,
            imageUrl = "https://storage.googleapis.com/stash_assets/stash_logo_128.png",
            name = itemName,
            description = description
        };
        StartCoroutine(RequestCheckoutUrlCoroutine(item, platform ?? CurrentPlatform(), playerId ?? userId, onUrl, onError));
    }

    private static string CurrentPlatform()
    {
#if UNITY_IOS
        return "IOS";
#elif UNITY_ANDROID
        return "ANDROID";
#else
        return Application.platform.ToString().ToUpper();
#endif
    }

    private IEnumerator RequestCheckoutUrlCoroutine(QuickPayItem item, string platform, string playerId, Action<string> onUrl, Action<string> onError)
    {
        var request = new QuickPayRequest
        {
            regionCode = "USA",
            currency = "USD",
            item = item,
            user = new QuickPayUser
            {
                id = playerId,
                validatedEmail = "test@domain.com",
                platform = platform
            }
        };

        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(request));
        using (var www = new UnityWebRequest(ApiBase + QUICK_PAY_PATH, "POST"))
        {
            www.uploadHandler = new UploadHandlerRaw(body);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");
            if (!TrySetHmacAuthHeader(www, body, onError))
                yield break;
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<QuickPayResponse>(www.downloadHandler.text);
                onUrl?.Invoke(response.url);
            }
            else
            {
                onError?.Invoke(FormatRequestError(www));
            }
        }
    }

    /// <summary>Request a pre-authenticated webshop URL. See https://docs.stash.gg/api/server-urls/GenerateAuthenticatedUrl for reference.</summary>
    /// <param name="target">Target destination: "DEFAULT", "HOME", "LOYALTY", "ROOT", or "STORE"</param>
    public void RequestAuthenticatedWebshopUrl(Action<string> onUrl, Action<string> onError, string target = "HOME")
    {
        StartCoroutine(RequestAuthenticatedWebshopUrlCoroutine(onUrl, onError, target));
    }

    private IEnumerator RequestAuthenticatedWebshopUrlCoroutine(Action<string> onUrl, Action<string> onError, string target)
    {
        var request = new AuthenticatedUrlRequest
        {
            user = new AuthenticatedUrlUser { id = userId },
            target = target
        };

        byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(request));
        using (var www = new UnityWebRequest(ApiBase + AUTHENTICATED_URL_PATH, "POST"))
        {
            www.uploadHandler = new UploadHandlerRaw(body);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");
            if (!TrySetHmacAuthHeader(www, body, onError))
                yield break;
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<AuthenticatedUrlResponse>(www.downloadHandler.text);
                onUrl?.Invoke(response.url);
            }
            else
            {
                onError?.Invoke(FormatRequestError(www));
            }
        }
    }

    /// <summary>
    /// Builds <c>x-stash-hmac-signature: v1;{appId};{unixMs};{base64Hmac}</c> over
    /// <c>{unixMs}.{body}</c> using the base64-decoded ingress secret.
    /// </summary>
    private bool TrySetHmacAuthHeader(UnityWebRequest www, byte[] body, Action<string> onError)
    {
        if (string.IsNullOrWhiteSpace(appId) || appId == "YOUR_APP_ID")
        {
            onError?.Invoke("Set App ID (Studio → Project Settings → App details) on StashLinkGenerator.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(ingressApiKey) ||
            ingressApiKey == "YOUR_INGRESS_API_KEY" ||
            ingressApiKey == "YOUR_STASH_API_KEY" ||
            ingressApiKey == "YOUR_TEST_API_KEY" ||
            ingressApiKey == "YOUR_INGRESS_SECRET")
        {
            onError?.Invoke("Set ingress API key (Studio → Project Settings → API Secrets) on StashLinkGenerator.");
            return false;
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(ingressApiKey);
        }
        catch (FormatException)
        {
            onError?.Invoke("Ingress secret must be the base64 value.");
            return false;
        }

        string unixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
        string signedMsg = unixMs + "." + Encoding.UTF8.GetString(body);
        using (var hmac = new HMACSHA256(key))
        {
            string sig = Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(signedMsg)));
            www.SetRequestHeader("x-stash-hmac-signature", $"v1;{appId};{unixMs};{sig}");
        }

        return true;
    }

    private static string FormatRequestError(UnityWebRequest www)
    {
        string body = www.downloadHandler != null ? www.downloadHandler.text : null;
        if (string.IsNullOrEmpty(body))
            return $"{www.responseCode} {www.error}";
        return $"{www.responseCode} {www.error}: {body}";
    }

    #endregion

    #region API models

    [Serializable] private class QuickPayRequest { public string regionCode; public string currency; public QuickPayItem item; public QuickPayUser user; }
    [Serializable] private class QuickPayItem { public string id; public string pricePerItem; public int quantity; public string imageUrl; public string name; public string description; }
    [Serializable] private class QuickPayUser { public string id; public string validatedEmail; public string regionCode; public string platform; }
    [Serializable] private class QuickPayResponse { public string id; public string url; public string regionCode; }
    [Serializable] private class AuthenticatedUrlRequest { public AuthenticatedUrlUser user; public string target; }
    [Serializable] private class AuthenticatedUrlUser { public string id; }
    [Serializable] private class AuthenticatedUrlResponse { public string url; }

    #endregion
}
