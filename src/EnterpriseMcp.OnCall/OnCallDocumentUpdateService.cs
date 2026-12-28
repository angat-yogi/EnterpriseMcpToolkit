using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace EnterpriseMcp.OnCall;

public sealed record OnCallUpdatePreview(string PreviewId, string DocumentId, string Title, string Operation, string? SearchText, string NewText, string RevisionId, DateTimeOffset ExpiresAt, string Notice);
public sealed record OnCallUpdateResult(string DocumentId, string Status);

public sealed class OnCallDocumentUpdateService
{
    private const int MaxText = 10_000;
    private readonly OnCallDocumentService _reader;
    private readonly HttpClient _http;
    private readonly Func<CancellationToken, Task<string>> _getToken;
    private readonly bool _enabled;
    private readonly HashSet<string> _allowedWrites;
    private readonly ConcurrentDictionary<string, PendingUpdate> _pending = new();
    private sealed record PendingUpdate(OnCallUpdatePreview Preview, string TabId);

    public OnCallDocumentUpdateService(OnCallDocumentService reader, HttpClient http, Func<CancellationToken, Task<string>> getToken, bool enabled, IEnumerable<string> allowedWriteIds)
    {
        _reader = reader;
        _http = http;
        _getToken = getToken;
        _enabled = enabled;
        _allowedWrites = new HashSet<string>(allowedWriteIds.Where(id => !string.IsNullOrWhiteSpace(id)), StringComparer.Ordinal);
    }

    public async Task<OnCallUpdatePreview> PreviewAsync(string? documentId, string operation, string? searchText, string newText, CancellationToken cancellationToken = default)
    {
        if (operation != "append" && operation != "replace") throw new ArgumentException("Operation must be append or replace.");
        if (string.IsNullOrWhiteSpace(newText) || newText.Length > MaxText) throw new ArgumentException("New text must contain 1–10,000 characters.");
        if (operation == "replace" && (string.IsNullOrWhiteSpace(searchText) || searchText.Length > MaxText))
            throw new ArgumentException("Replace requires 1–10,000 characters of search text.");
        var document = await _reader.GetDocumentAsync(documentId, cancellationToken);
        if (!_allowedWrites.Contains(document.DocumentId)) throw new InvalidOperationException("This document is not approved for updates.");
        if (string.IsNullOrEmpty(document.RevisionId) || string.IsNullOrEmpty(document.FirstTabId))
            throw new InvalidOperationException("Google did not return the revision and first tab needed for a safe update.");
        var now = DateTimeOffset.UtcNow;
        foreach (var item in _pending)
            if (item.Value.Preview.ExpiresAt <= now) _pending.TryRemove(item.Key, out _);
        if (_pending.Count >= 100) throw new InvalidOperationException("Too many pending previews; try again after existing previews expire.");
        var preview = new OnCallUpdatePreview(Guid.NewGuid().ToString("N"), document.DocumentId, document.Title, operation,
            operation == "replace" ? searchText : null, newText, document.RevisionId, now.AddMinutes(10),
            operation == "replace" ? "Preview only. Replace all case-sensitive occurrences in the first tab after explicit user approval." : "Preview only. Append to the first tab after explicit user approval.");
        _pending[preview.PreviewId] = new PendingUpdate(preview, document.FirstTabId);
        return preview;
    }

    public async Task<OnCallUpdateResult> ApplyAsync(string previewId, CancellationToken cancellationToken = default)
    {
        if (!_enabled) throw new InvalidOperationException("Document updates are disabled. Set OnCall:EnableDocumentUpdates to true explicitly.");
        if (string.IsNullOrWhiteSpace(previewId) || !_pending.TryRemove(previewId, out var pending))
            throw new InvalidOperationException("The update preview is missing or has already been used. Create a new preview.");
        var preview = pending.Preview;
        if (preview.ExpiresAt <= DateTimeOffset.UtcNow) throw new InvalidOperationException("The update preview expired. Create a new preview.");
        object operation = preview.Operation == "append"
            ? new { insertText = new { endOfSegmentLocation = new { tabId = pending.TabId }, text = preview.NewText } }
            : new { replaceAllText = new { containsText = new { text = preview.SearchText, matchCase = true }, replaceText = preview.NewText, tabsCriteria = new { tabIds = new[] { pending.TabId } } } };
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://docs.googleapis.com/v1/documents/{preview.DocumentId}:batchUpdate");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await _getToken(cancellationToken));
        request.Content = JsonContent.Create(new { requests = new[] { operation }, writeControl = new { requiredRevisionId = preview.RevisionId } });
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Google Docs update failed with HTTP {(int)response.StatusCode}; create a new preview after checking the document.");
        if (preview.Operation == "replace")
        {
            using var result = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            if (!result.RootElement.TryGetProperty("replies", out var replies) || replies.ValueKind != JsonValueKind.Array || replies.GetArrayLength() == 0 ||
                !replies[0].TryGetProperty("replaceAllText", out var replacement) || replacement.ValueKind != JsonValueKind.Object)
                return new OnCallUpdateResult(preview.DocumentId, "Update submitted, but Google did not report a replacement count. Refresh the document to verify the result.");
            var occurrences = 0;
            if (replacement.TryGetProperty("occurrencesChanged", out var count) && !count.TryGetInt32(out occurrences))
                return new OnCallUpdateResult(preview.DocumentId, "Update submitted, but Google returned an invalid replacement count. Refresh the document to verify the result.");
            return new OnCallUpdateResult(preview.DocumentId, $"Google Docs reported {occurrences} replacement(s). Refresh the document to verify the result.");
        }
        return new OnCallUpdateResult(preview.DocumentId, "Update submitted to Google Docs. Refresh the document to verify the result.");
    }
}
