using System;
using System.Drawing;

namespace WzComparerR2.CharaSimControl
{
    internal static class ModernTooltipTypography
    {
        internal const string DefaultFontFamily = "宋体";
        private static string fontFamilyName = DefaultFontFamily;

        internal static Font TitleFont { get; private set; } = new Font(DefaultFontFamily, 14, FontStyle.Bold, GraphicsUnit.Pixel);
        internal static Font DetailFont { get; private set; } = new Font(DefaultFontFamily, 11, FontStyle.Regular, GraphicsUnit.Pixel);
        internal static Font DetailBoldFont { get; private set; } = new Font(DefaultFontFamily, 11, FontStyle.Bold, GraphicsUnit.Pixel);

        internal static void SetFontFamily(string fontName)
        {
            if (string.Equals(fontFamilyName, fontName, StringComparison.OrdinalIgnoreCase))
                return;

            var title = new Font(fontName, 14, FontStyle.Bold, GraphicsUnit.Pixel);
            var detail = new Font(fontName, 11, FontStyle.Regular, GraphicsUnit.Pixel);
            var detailBold = new Font(fontName, 11, FontStyle.Bold, GraphicsUnit.Pixel);
            TitleFont.Dispose();
            DetailFont.Dispose();
            DetailBoldFont.Dispose();
            TitleFont = title;
            DetailFont = detail;
            DetailBoldFont = detailBold;
            fontFamilyName = fontName;
        }
    }
}
