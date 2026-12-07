using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stash.Editor
{
    /// <summary>
    /// Reads the linking code from QR content with the native scanner's rules (StashLinkingCode on Android,
    /// StashNativeLinkingCode on iOS), so the Editor scanner delivers what a device would. A webshop shows the URL of its
    /// linking page, for example <c>https://hub.example.com/verify-custom-login?redirect=game%3A%2F%2Flogin%3Fcode%3Dabc%3D</c>,
    /// which opens the game's deep link <c>game://login?code=abc=</c>. Either form yields <c>abc=</c>. Query values are
    /// percent-decoded without turning <c>+</c> into a space: codes are base64 text, where <c>+</c> is a literal character.
    /// </summary>
    internal static class StashLinkingCode
    {
        private const string LinkingPage = "verify-custom-login";
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        /// <summary>The linking code, or null when the content is not a webshop linking QR code.</summary>
        public static string FromContent(string content)
        {
            if (content == null) return null;
            var text = content.Trim();
            var scheme = Scheme(text);
            if (scheme == null) return null;
            // The game's deep link itself, as the linking page would open it.
            if (scheme != "http" && scheme != "https") return CodeFromDeepLink(text);
            if (text.Length < scheme.Length + 3 || text.Substring(scheme.Length + 1, 2) != "//") return null;
            var path = WithoutQuery(text.Substring(scheme.Length + 3));
            var slash = path.LastIndexOf('/');
            if (slash < 0 || !string.Equals(path.Substring(slash + 1), LinkingPage, StringComparison.OrdinalIgnoreCase)) return null;
            var redirect = QueryValue(text, "redirect");
            return redirect == null || Scheme(redirect) == null ? null : CodeFromDeepLink(redirect);
        }

        private static string CodeFromDeepLink(string link)
        {
            var code = QueryValue(link, "code");
            return IsCode(code) ? code : null;
        }

        /// <summary>The first decoded value of <paramref name="name"/> in the URL's query; null if absent or malformed.</summary>
        private static string QueryValue(string url, string name)
        {
            var rest = WithoutFragment(url);
            var start = rest.IndexOf('?');
            if (start < 0) return null;
            foreach (var pair in rest.Substring(start + 1).Split('&'))
            {
                var equals = pair.IndexOf('=');
                var key = equals < 0 ? pair : pair.Substring(0, equals);
                if (name == PercentDecode(key))
                    return equals < 0 ? "" : PercentDecode(pair.Substring(equals + 1));
            }
            return null;
        }

        private static string WithoutFragment(string url)
        {
            var hash = url.IndexOf('#');
            return hash < 0 ? url : url.Substring(0, hash);
        }

        private static string WithoutQuery(string url)
        {
            var rest = WithoutFragment(url);
            var query = rest.IndexOf('?');
            return query < 0 ? rest : rest.Substring(0, query);
        }

        /// <summary>
        /// The lowercased scheme of an absolute URL (RFC 3986: a letter, then letters, digits, '+', '-' or '.', then ':'),
        /// or null when the text has none.
        /// </summary>
        private static string Scheme(string url)
        {
            var colon = url.IndexOf(':');
            if (colon <= 0 || !IsAsciiLetter(url[0])) return null;
            for (var i = 1; i < colon; i++)
            {
                var c = url[i];
                if (!IsAsciiLetter(c) && !(c >= '0' && c <= '9') && c != '+' && c != '-' && c != '.') return null;
            }
            return url.Substring(0, colon).ToLowerInvariant();
        }

        private static bool IsAsciiLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');

        private static bool IsCode(string code)
        {
            if (string.IsNullOrEmpty(code)) return false;
            for (var i = 0; i < code.Length; i++)
            {
                if (char.IsWhiteSpace(code, i) || char.IsControl(code, i)
                    || CharUnicodeInfo.GetUnicodeCategory(code, i) == UnicodeCategory.Format)
                    return false;
                if (char.IsHighSurrogate(code, i)) i++;
            }
            return true;
        }

        /// <summary>Decodes %XX escapes as UTF-8; null for a malformed escape or invalid UTF-8.</summary>
        private static string PercentDecode(string value)
        {
            if (value.IndexOf('%') < 0) return value;
            var bytes = new List<byte>(value.Length);
            for (var i = 0; i < value.Length; i++)
            {
                var c = value[i];
                if (c != '%')
                {
                    var length = char.IsHighSurrogate(c) && i + 1 < value.Length ? 2 : 1;
                    bytes.AddRange(Encoding.UTF8.GetBytes(value.Substring(i, length)));
                    i += length - 1;
                    continue;
                }
                if (i + 2 >= value.Length) return null;
                var high = HexValue(value[i + 1]);
                var low = HexValue(value[i + 2]);
                if (high < 0 || low < 0) return null;
                bytes.Add((byte)(high * 16 + low));
                i += 2;
            }
            try { return StrictUtf8.GetString(bytes.ToArray()); }
            catch (DecoderFallbackException) { return null; }
        }

        private static int HexValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
