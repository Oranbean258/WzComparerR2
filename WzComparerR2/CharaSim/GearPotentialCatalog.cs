using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using WzComparerR2.PluginBase;
using WzComparerR2.Text;
using WzComparerR2.WzLib;

namespace WzComparerR2.CharaSim
{
    internal sealed class GearPotentialCatalog
    {
        private const string ItemOptionPath = "Item/ItemOption.img";
        private static readonly Regex SummaryArgument = new Regex(@"#([A-Za-z][A-Za-z0-9_]*)", RegexOptions.CultureInvariant);
        private readonly Dictionary<(GearGrade Grade, bool Additional), IReadOnlyList<Potential>> options = new();

        internal GearPotentialCatalog(Gear gear)
            : this(gear, FindItemOptions(gear.SourceWzFile))
        {
        }

        internal GearPotentialCatalog(Gear gear, Wz_Node itemOptions)
        {
            HasData = itemOptions?.Nodes.Count > 0;
            if (!HasData)
            {
                return;
            }

            gear.Props.TryGetValue(GearPropType.reqLevel, out int requiredLevel);
            requiredLevel = Math.Max(0, requiredLevel);
            int potentialLevel = Potential.GetPotentialLevel(requiredLevel);
            string levelName = potentialLevel.ToString(CultureInfo.InvariantCulture);
            var entries = new Dictionary<int, Potential>();
            foreach (var node in itemOptions.Nodes)
            {
                if (!int.TryParse(node.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int code) ||
                    !IsEquipmentPotentialCode(code) || entries.ContainsKey(code))
                {
                    continue;
                }

                var level = node.Nodes["level"]?.Nodes[levelName];
                if (level == null || node.Nodes["info"]?.Nodes["string"]?.Value is not string template || string.IsNullOrWhiteSpace(template))
                {
                    continue;
                }

                var potential = ReadOption(node, potentialLevel);
                if (potential == null || potential.reqLevel < 0 || potential.reqLevel > requiredLevel ||
                    !Potential.CheckOptionType(potential.optionType, gear.type))
                {
                    continue;
                }

                var summary = FormatSummary(template, level);
                if (summary != null)
                {
                    potential.stringSummary = summary;
                    entries.Add(code, potential);
                }
            }

            foreach (var group in entries.Values.GroupBy(option => ((GearGrade)(option.code / 10000), option.IsPotentialEx)))
            {
                options.Add(group.Key, group.OrderBy(option => option.code).ToArray());
            }
        }

        internal bool HasData { get; }

        internal IReadOnlyList<Potential> GetOptions(GearGrade grade, bool additional)
            => options.TryGetValue((grade, additional), out var entries) ? entries : Array.Empty<Potential>();

        private static Wz_Node FindItemOptions(Wz_File source)
        {
            var table = PluginManager.FindWz(ItemOptionPath, source);
            // Separately opened Character and Item files use the app's normal global lookup.
            return table ?? (source != null ? PluginManager.FindWz(ItemOptionPath) : null);
        }

        private static bool IsEquipmentPotentialCode(int code)
        {
            // The ten-thousands digit stores the line grade (0–4). Equipment pools use
            // thousands digit 0 for main lines and 2 for additional lines.
            return code > 0 && code / 10000 <= (int)GearGrade.SS && code / 1000 % 10 is 0 or 2;
        }

        private static Potential ReadOption(Wz_Node node, int potentialLevel)
        {
            try
            {
                return Potential.CreateFromNode(node, potentialLevel);
            }
            catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                return null;
            }
        }

        private static string FormatSummary(string template, Wz_Node level)
        {
            bool missingArgument = false;
            string summary = SummaryArgument.Replace(template, match =>
            {
                string name = match.Groups[1].Value;
                var node = level.Nodes[name];
                string value = node?.Value switch
                {
                    byte or short or int or long => Convert.ToString(node.Value, CultureInfo.CurrentCulture),
                    float number when !float.IsNaN(number) && !float.IsInfinity(number) => number.ToString(CultureInfo.CurrentCulture),
                    double number when !double.IsNaN(number) && !double.IsInfinity(number) => number.ToString(CultureInfo.CurrentCulture),
                    string number when decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal parsed)
                        => parsed.ToString(CultureInfo.CurrentCulture),
                    _ => null,
                };
                if (name == "face" && node != null)
                {
                    return "0";
                }
                if (value != null)
                {
                    return value;
                }
                // #c starts a color span in WZ descriptions and is not an argument.
                if (node != null || !name.StartsWith("c", StringComparison.Ordinal) || Enum.TryParse<GearPropType>(name, out _))
                {
                    missingArgument = true;
                }
                return match.Value;
            });
            if (missingArgument)
            {
                return null;
            }

            string label = string.Concat(Parser.Parse(summary).Select(element => element is Span span ? span.Text : " ")).Trim();
            return label.Length > 0 ? label : null;
        }
    }
}
