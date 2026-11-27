using System.Net;
using System.Text.RegularExpressions;
using Markdig;

namespace PoE.Notes;

public static partial class NotesPreview
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .Build();

    public const string ContentElementId = "note-content";

    [GeneratedRegex(@"\[\[copy\]\s*([^\]]+)\]", RegexOptions.IgnoreCase)]
    private static partial Regex CopyChipPattern();

    public static string ToPreviewDocument(string? markdown)
    {
        var source = markdown ?? "";
        var body = string.IsNullOrWhiteSpace(source)
            ? """<p class="empty-hint">Double-click to edit this note.</p>"""
            : Markdown.ToHtml(ExpandCopyChips(source), Pipeline);

        return $$"""
            <!DOCTYPE html>
            <html>
            <head>
            <meta charset="utf-8" />
            <style>
            html, body {
              margin: 0;
              padding: 0;
              background: #1E1F22;
              color: #F2F3F5;
              font-family: 'Segoe UI', sans-serif;
              font-size: 14px;
              line-height: 1.5;
            }
            body { padding: 12px 14px; }
            h1, h2, h3, h4 { color: #F2F3F5; margin: 0.8em 0 0.35em; }
            h1 { font-size: 1.45em; }
            h2 { font-size: 1.25em; }
            h3 { font-size: 1.1em; }
            p { margin: 0.45em 0; }
            ul, ol { margin: 0.45em 0; padding-left: 1.4em; }
            li { margin: 0.15em 0; }
            code {
              background: #2a2a2a;
              padding: 1px 5px;
              border-radius: 3px;
              font-family: Consolas, 'Courier New', monospace;
              font-size: 0.95em;
            }
            pre {
              background: #2a2a2a;
              padding: 10px 12px;
              border-radius: 4px;
              overflow-x: auto;
            }
            pre code { background: transparent; padding: 0; }
            a { color: #3D8BFF; }
            blockquote {
              border-left: 3px solid #F2F3F5;
              margin: 0.5em 0;
              padding: 0.1em 0 0.1em 12px;
              opacity: 0.92;
            }
            hr { border: 0; border-top: 1px solid #444; margin: 0.8em 0; }
            table { border-collapse: collapse; margin: 0.5em 0; }
            th, td { border: 1px solid #444; padding: 4px 8px; }
            .empty-hint { opacity: 0.65; font-style: italic; }
            .copy-chip {
              display: inline-block;
              background: #2a2a2a;
              border: 1px solid #555;
              border-radius: 4px;
              padding: 0 7px;
              margin: 0 1px;
              font-family: Consolas, 'Courier New', monospace;
              font-size: 0.95em;
              color: #F2F3F5;
              cursor: pointer;
              user-select: none;
              vertical-align: baseline;
              line-height: 1.45;
            }
            .copy-chip:hover { border-color: #3D8BFF; background: #333; }
            .copy-chip.copied { border-color: #F2F3F5; }
            .copy-chip .copy-icon { opacity: 0.55; font-size: 0.85em; margin-left: 4px; }
            </style>
            </head>
            <body>
            <div id="{{ContentElementId}}">
            {{body}}
            </div>
            <script>
            document.addEventListener('copy', function(e) {
              const sel = window.getSelection();
              if (!sel || sel.isCollapsed) return;
              if (sel.anchorNode && sel.anchorNode.parentElement && sel.anchorNode.parentElement.closest('.copy-chip'))
                return;
              e.preventDefault();
              e.clipboardData.setData('text/plain', sel.toString());
            });
            document.body.addEventListener('click', function(e) {
              const chip = e.target.closest('.copy-chip');
              if (!chip) return;
              e.preventDefault();
              e.stopPropagation();
              const text = chip.getAttribute('data-copy') || chip.textContent || '';
              if (window.chrome && window.chrome.webview)
                window.chrome.webview.postMessage(JSON.stringify({ type: 'copy', text: text }));
              chip.classList.add('copied');
              const icon = chip.querySelector('.copy-icon');
              if (icon) icon.textContent = '✓';
              window.setTimeout(function() {
                chip.classList.remove('copied');
                if (icon) icon.textContent = '⧉';
              }, 900);
            });
            document.body.addEventListener('dblclick', function(e) {
              if (e.target.closest('.copy-chip')) {
                e.preventDefault();
                e.stopPropagation();
                return;
              }
              if (window.chrome && window.chrome.webview)
                window.chrome.webview.postMessage('edit');
            });
            </script>
            </body>
            </html>
            """;
    }

    private static string ExpandCopyChips(string markdown) =>
        CopyChipPattern().Replace(markdown, match =>
        {
            var text = match.Groups[1].Value.Trim();
            if (text.Length == 0)
                return match.Value;
            var encoded = WebUtility.HtmlEncode(text);
            return $"""<span class="copy-chip" data-copy="{encoded}" title="Click to copy">{encoded}<span class="copy-icon">&#x29C9;</span></span>""";
        });
}
