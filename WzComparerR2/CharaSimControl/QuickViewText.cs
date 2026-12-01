using System;
using System.Globalization;
using System.Resources;

namespace WzComparerR2.CharaSimControl
{
    internal static class QuickViewText
    {
        private static readonly ResourceManager Resources = new ResourceManager(
            "WzComparerR2.CharaSimControl.QuickViewText", typeof(QuickViewText).Assembly);

        // The neutral catalog contains Simplified Chinese. A QuickViewText.en.resx
        // satellite can provide English using the same keys.
        public static string Get(string key)
        {
            return Resources.GetString(key, CultureInfo.CurrentUICulture)
                ?? throw new InvalidOperationException($"Missing quick view text: {key}");
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), args);
        }
    }
}
