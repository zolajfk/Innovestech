using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.IO;
using System.Threading.Tasks;

public class RecaptchaVerifier
{
    private static readonly HttpClient _httpClient = new HttpClient();
    private const string VerifyUrl = "https://www.google.com/recaptcha/api/siteverify";
    private readonly string _secretKey;

    public RecaptchaVerifier(string secretKey)
    {
        _secretKey = secretKey;
    }

    public async Task<RecaptchaResponse> VerifyAsync(string token, string userIp = null)
    {
        var parameters = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>("secret", _secretKey),
            new KeyValuePair<string, string>("response", token)
        };

        if (!string.IsNullOrEmpty(userIp))
            parameters.Add(new KeyValuePair<string, string>("remoteip", userIp));

        using (var content = new FormUrlEncodedContent(parameters))
        {
            var httpResponse = await _httpClient.PostAsync(VerifyUrl, content);
            httpResponse.EnsureSuccessStatusCode();

            var json = await httpResponse.Content.ReadAsStringAsync();
            return Deserialize<RecaptchaResponse>(json);
        }
    }

    private static T Deserialize<T>(string json)
    {
        var serializer = new DataContractJsonSerializer(typeof(T));
        using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)))
            return (T)serializer.ReadObject(ms);
    }
}

[DataContract]
public class RecaptchaResponse
{
    [DataMember(Name = "success")]
    public bool Success { get; set; }

    // reCAPTCHA v3 only: 0.0 (likely bot) to 1.0 (likely human)
    [DataMember(Name = "score")]
    public double Score { get; set; }

    [DataMember(Name = "action")]
    public string Action { get; set; }

    [DataMember(Name = "challenge_ts")]
    public string ChallengeTimestamp { get; set; }

    [DataMember(Name = "hostname")]
    public string Hostname { get; set; }

    [DataMember(Name = "error-codes")]
    public string[] ErrorCodes { get; set; }

    public bool HasErrors => ErrorCodes != null && ErrorCodes.Length > 0;

    public string ErrorSummary => HasErrors ? string.Join(", ", ErrorCodes) : null;
}