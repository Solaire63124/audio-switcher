using System;
using System.Collections.Generic;
using System.Linq;

namespace AudioSwitcher
{
    /// <summary>
    /// Resolves a saved favorite to a current audio endpoint. Bluetooth endpoint
    /// IDs are not always stable across reconnects, so fall back to a normalized
    /// friendly-name match (e.g. "耳机 (Yanjie的AirPods Max - Find My)").
    /// </summary>
    internal static class FavoriteDevices
    {
        public static AudioDevice Resolve(FavoriteDevice favorite, IEnumerable<AudioDevice> devices)
        {
            if (favorite == null || devices == null) return null;
            List<AudioDevice> list = devices as List<AudioDevice> ?? devices.ToList();

            AudioDevice byId = list.FirstOrDefault(
                d => string.Equals(d.Id, favorite.Id, StringComparison.OrdinalIgnoreCase));

            string target = Normalize(favorite.Name);
            List<AudioDevice> nameMatches = target.Length == 0
                ? new List<AudioDevice>()
                : list.Where(d => string.Equals(Normalize(d.Name), target, StringComparison.Ordinal))
                      .ToList();

            if (byId != null)
            {
                if (byId.Active) return byId;
                // Reconnecting Bluetooth often creates a new endpoint id while the
                // old (unplugged) endpoint remains. Prefer an active endpoint with
                // the same name over the stale id.
                AudioDevice activeName = nameMatches
                    .Where(d => d.Active)
                    .OrderByDescending(d => d.Name.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) < 0)
                    .FirstOrDefault();
                if (activeName != null) return activeName;
                return byId;
            }

            if (target.Length == 0) return null;

            List<AudioDevice> candidates = list
                .Where(d => string.Equals(Normalize(d.Name), target, StringComparison.Ordinal))
                .ToList();

            if (candidates.Count == 0)
            {
                candidates = list
                    .Where(d =>
                    {
                        string normalized = Normalize(d.Name);
                        return normalized.Length > 0 &&
                               (normalized.Contains(target) || target.Contains(normalized));
                    })
                    .ToList();
            }

            if (candidates.Count == 0) return null;

            return candidates
                .OrderByDescending(d => d.Active)
                .ThenByDescending(d => d.Name.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) < 0)
                .ThenByDescending(d => string.Equals(d.Name, favorite.Name, StringComparison.OrdinalIgnoreCase))
                .First();
        }

        /// <summary>
        /// A stale id may only be replaced when the match is unambiguous, otherwise
        /// two AirPods endpoints (A2DP / Hands-Free) share the same name.
        /// </summary>
        public static bool CanMigrate(FavoriteDevice favorite, AudioDevice resolved, IEnumerable<AudioDevice> devices)
        {
            if (resolved == null) return false;
            if (resolved.Active) return true;
            string target = Normalize(favorite.Name);
            return devices.Count(d => string.Equals(Normalize(d.Name), target, StringComparison.Ordinal)) == 1;
        }

        public static string Normalize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            string text = name.ToLowerInvariant();
            string[] tokens =
            {
                " - find my", "find my", "hands-free", "handsfree", "stereo",
                "耳机", "扬声器", "headphones", "speakers"
            };
            foreach (string token in tokens)
            {
                text = text.Replace(token, string.Empty);
            }
            text = text.Replace("(", string.Empty)
                       .Replace(")", string.Empty)
                       .Replace("-", string.Empty)
                       .Replace(" ", string.Empty)
                       .Replace("·", string.Empty)
                       .Replace("_", string.Empty);

            int digits = 0;
            while (digits < text.Length && char.IsDigit(text[digits])) digits++;
            if (digits > 0 && digits < text.Length)
            {
                text = text.Substring(digits);
            }
            return text;
        }
    }
}
