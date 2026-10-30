using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
namespace WebAdmin.Services;
public class ApiClient
{
    private readonly HttpClient _http;
    private readonly IHttpContextAccessor _accessor;
    public ApiClient(HttpClient http, IHttpContextAccessor accessor)
    {
        _http = http;
        _accessor = accessor;
    }
    private void GanToken()
    {
        var token = _accessor.HttpContext?.Session.GetString("Token");
        _http.DefaultRequestHeaders.Authorization = string.IsNullOrEmpty(token)
            ? null
            : new AuthenticationHeaderValue("Bearer", token);
    }
    public async Task<T?> GetAsync<T>(string url)
    {
        GanToken();
        var res = await _http.GetAsync(url);
        if (!res.IsSuccessStatusCode) return default;
        var json = await res.Content.ReadAsStringAsync();
        return JsonConvert.DeserializeObject<T>(json);
    }
    public async Task<(bool ThanhCong, string? Loi, T? DuLieu)> PostAsync<T>(string url, object body)
    {
        GanToken();
        var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        var res = await _http.PostAsync(url, content);
        var json = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) return (false, json, default);
        return (true, null, JsonConvert.DeserializeObject<T>(json));
    }
    public async Task<(bool ThanhCong, string? Loi)> PutAsync(string url, object body)
    {
        GanToken();
        var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
        var res = await _http.PutAsync(url, content);
        var json = await res.Content.ReadAsStringAsync();
        return res.IsSuccessStatusCode ? (true, null) : (false, json);
    }
    // Gửi ảnh lên Backend.API lưu vào wwwroot/images/{folder}, trả về danh sách đường dẫn "/images/{folder}/..."
    public async Task<(List<string> Urls, string? Loi)> UploadAnhAsync(string folder, IEnumerable<IFormFile?>? files)
    {
        var list = files?.Where(f => f != null && f.Length > 0).Select(f => f!).ToList() ?? new List<IFormFile>();
        if (list.Count == 0) return (new List<string>(), null);
        GanToken();
        using var content = new MultipartFormDataContent();
        foreach (var f in list)
        {
            var part = new StreamContent(f.OpenReadStream());
            part.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(f.ContentType) ? "application/octet-stream" : f.ContentType);
            content.Add(part, "files", f.FileName);
        }
        var res = await _http.PostAsync($"api/uploads/{folder}", content);
        var json = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) return (new List<string>(), json);
        var urls = Newtonsoft.Json.Linq.JObject.Parse(json)["urls"]?.ToObject<List<string>>() ?? new List<string>();
        return (urls, null);
    }
    // Gửi 1 file kèm các trường form, trả về JSON thô của API (thành công hoặc lỗi)
    public async Task<(bool ThanhCong, string Json)> PostFileAsync(string url, Stream file, string tenFile, Dictionary<string, string> truong)
    {
        GanToken();
        using var content = new MultipartFormDataContent();
        var part = new StreamContent(file);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(part, "file", tenFile);
        foreach (var (k, v) in truong) content.Add(new StringContent(v), k);
        var res = await _http.PostAsync(url, content);
        return (res.IsSuccessStatusCode, await res.Content.ReadAsStringAsync());
    }
    public async Task<byte[]?> GetBytesAsync(string url)
    {
        GanToken();
        var res = await _http.GetAsync(url);
        return res.IsSuccessStatusCode ? await res.Content.ReadAsByteArrayAsync() : null;
    }
    // Lấy câu thông báo dễ đọc từ JSON lỗi của API ({ message }, ValidationProblem { errors } hoặc chuỗi thường)
    public static string DocLoi(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "Có lỗi xảy ra, vui lòng thử lại.";
        try
        {
            var token = Newtonsoft.Json.Linq.JToken.Parse(json);
            if (token.Type == Newtonsoft.Json.Linq.JTokenType.String) return token.ToString();
            var errors = token["errors"] as Newtonsoft.Json.Linq.JObject;
            if (errors != null)
                return string.Join(" ", errors.Properties().SelectMany(p => p.Value.Select(v => v.ToString())));
            var message = token["message"]?.ToString();
            if (!string.IsNullOrEmpty(message)) return message;
        }
        catch (JsonException)
        {
            return json;
        }
        return json;
    }
    public async Task<(bool ThanhCong, string? Loi)> DeleteAsync(string url)
    {
        GanToken();
        var res = await _http.DeleteAsync(url);
        var json = await res.Content.ReadAsStringAsync();
        return res.IsSuccessStatusCode ? (true, null) : (false, json);
    }
}