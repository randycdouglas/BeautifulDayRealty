using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;

namespace BeautifulDay.Tests;

/// <summary>A cookie-keeping client that reads a page, finds a form on it and posts it back the way a browser would (hidden fields, antiforgery token, handler name).</summary>
public sealed class AdminSession
{
    private readonly HttpClient client;

    public AdminSession(HttpClient client) => this.client = client;

    public static HttpClient NewClient<T>(WebApplicationFactory<T> factory, string baseAddress) where T : class =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true, BaseAddress = new Uri(baseAddress) });

    public static AdminSession Anonymous(WebApplicationFactory<Program> factory) => new(NewClient(factory, "https://localhost"));

    public static async Task<AdminSession> SignedInAsync(WebApplicationFactory<Program> factory, string email = SiteFactory.AdminEmail, string password = SiteFactory.AdminPassword)
    {
        var session = Anonymous(factory);
        var response = await session.SubmitAsync("/account/login", "login", new() { ["Email"] = email, ["Password"] = password });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return session;
    }

    public HttpClient Client => client;

    public Task<HttpResponseMessage> GetAsync(string path) => client.GetAsync(path);

    public async Task<IHtmlDocument> GetDocAsync(string path)
    {
        var response = await client.GetAsync(path);
        return await ParseAsync(response);
    }

    public static async Task<IHtmlDocument> ParseAsync(HttpResponseMessage response) =>
        await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync(), default);

    /// <summary>Finds the form named <paramref name="formName"/> (its <c>_handler</c> value) on the page and posts it. A null value leaves a field out (an unticked box).</summary>
    public async Task<HttpResponseMessage> SubmitAsync(string path, string formName, Dictionary<string, string?> values, (string Field, string FileName, byte[] Data)? file = null)
    {
        var doc = await GetDocAsync(path);
        var form = doc.QuerySelectorAll("form").OfType<IHtmlFormElement>()
            .FirstOrDefault(f => f.QuerySelector("input[name=_handler]")?.GetAttribute("value") == formName)
            ?? throw new InvalidOperationException($"No form '{formName}' on {path}. Forms: " + string.Join(", ", doc.QuerySelectorAll("form input[name=_handler]").Select(i => i.GetAttribute("value"))));
        return await PostFormAsync(form, path, values, file);
    }

    public async Task<HttpResponseMessage> PostFormAsync(IHtmlFormElement form, string path, Dictionary<string, string?> values, (string Field, string FileName, byte[] Data)? file = null)
    {
        var fields = new List<KeyValuePair<string, string>>();
        foreach (var el in form.QuerySelectorAll("input, textarea, select"))
        {
            var name = el.GetAttribute("name");
            if (string.IsNullOrEmpty(name) || el.HasAttribute("disabled")) continue;
            if (values.ContainsKey(name)) continue; // supplied below
            switch (el)
            {
                case IHtmlInputElement { Type: "checkbox" or "radio" } box:
                    if (box.IsChecked) fields.Add(new(name, string.IsNullOrEmpty(box.Value) ? "on" : box.Value));
                    break;
                case IHtmlInputElement { Type: "submit" or "button" or "file" }:
                    break;
                case IHtmlInputElement input:
                    fields.Add(new(name, input.Value ?? ""));
                    break;
                case IHtmlTextAreaElement area:
                    fields.Add(new(name, area.Value));
                    break;
                case IHtmlSelectElement select:
                    fields.Add(new(name, select.SelectedOptions.FirstOrDefault()?.Value ?? select.Options.FirstOrDefault()?.Value ?? ""));
                    break;
            }
        }
        foreach (var (name, value) in values)
        {
            if (value is not null) fields.Add(new(name, value));
        }
        // Note: a checkbox left in the page's own state is sent unless the caller names it (null = unticked, "on" = ticked).

        var action = string.IsNullOrEmpty(form.GetAttribute("action")) ? path : form.GetAttribute("action")!;
        HttpContent content;
        if (file is { } f)
        {
            var multipart = new MultipartFormDataContent();
            foreach (var kv in fields) multipart.Add(new StringContent(kv.Value), kv.Key);
            multipart.Add(new ByteArrayContent(f.Data), f.Field, f.FileName);
            content = multipart;
        }
        else
        {
            content = new FormUrlEncodedContent(fields);
        }
        return await client.PostAsync(action, content);
    }

    /// <summary>Posts without the antiforgery token (and without any hidden field).</summary>
    public Task<HttpResponseMessage> PostBareAsync(string path, Dictionary<string, string> values) => client.PostAsync(path, new FormUrlEncodedContent(values));

    /// <summary>The redirect target; a same-host absolute address is reduced to its path and query, any other address is kept whole.</summary>
    public static string? Location(HttpResponseMessage r)
    {
        var location = r.Headers.Location;
        if (location is null) return null;
        var host = r.RequestMessage?.RequestUri?.Host;
        return location.IsAbsoluteUri && string.Equals(location.Host, host, StringComparison.OrdinalIgnoreCase) ? location.PathAndQuery : location.ToString();
    }
}
