using System;
using System.Drawing;

namespace WzComparerR2.CharaSimControl
{
    internal static class ModernTooltipTypography
    {
        internal const string DefaultFontFamily = "宋体";
        private const int TitleFontSize = 14;
        private const int DetailFontSize = 12;
        private static string fontFamilyName = DefaultFontFamily;

        internal static Font TitleFont { get; private set; } = new Font(DefaultFontFamily, TitleFontSize, FontStyle.Bold, GraphicsUnit.Pixel);
        internal static Font DetailFont { get; private set; } = new Font(DefaultFontFamily, DetailFontSize, FontStyle.Regular, GraphicsUnit.Pixel);
        internal static readonly Font SetCountFont = new Font("morris9", 12, FontStyle.Bold, GraphicsUnit.Pixel);

        internal static void SetFontFamily(string fontName)
        {
            if (string.Equals(fontFamilyName, fontName, StringComparison.OrdinalIgnoreCase))
                return;

            var title = new Font(fontName, TitleFontSize, FontStyle.Bold, GraphicsUnit.Pixel);
            var detail = new Font(fontName, DetailFontSize, FontStyle.Regular, GraphicsUnit.Pixel);
            TitleFont.Dispose();
            DetailFont.Dispose();
            TitleFont = title;
            DetailFont = detail;
            fontFamilyName = fontName;
        }
    }
}
