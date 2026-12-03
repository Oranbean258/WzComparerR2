using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using WzComparerR2.CharaSim;

namespace WzComparerR2.CharaSimControl
{
    internal sealed class FrmGearEnhancement : Form
    {
        private static readonly PotentialRank[] PotentialGrades =
        {
            new PotentialRank(GearGrade.C, "无"),
            new PotentialRank(GearGrade.B, "B 级"),
            new PotentialRank(GearGrade.A, "A 级"),
            new PotentialRank(GearGrade.S, "S 级"),
            new PotentialRank(GearGrade.SS, "SS / L 级"),
        };

        private static readonly (GearPropType Property, string Label)[] StatFields =
        {
            (GearPropType.incSTR, "力量"),
            (GearPropType.incDEX, "敏捷"),
            (GearPropType.incINT, "智力"),
            (GearPropType.incLUK, "运气"),
            (GearPropType.incPAD, "攻击力"),
            (GearPropType.incMAD, "魔法攻击力"),
            (GearPropType.incMHP, "最大 HP"),
            (GearPropType.incMMP, "最大 MP"),
            (GearPropType.incPDD, "防御力"),
        };

        private readonly Gear original;
        private readonly Gear current;
        private readonly GearEnhancementRules rules;
        private readonly GearPotentialCatalog potentialCatalog;
        private readonly NumericUpDown stars = new NumericUpDown();
        private readonly TextBox scrollUsed = new TextBox();
        private readonly TextBox scrollRemaining = new TextBox();
        private readonly ComboBox mainGrade = new ComboBox();
        private readonly ComboBox additionalGrade = new ComboBox();
        private readonly ComboBox[] mainOptions = new ComboBox[3];
        private readonly ComboBox[] additionalOptions = new ComboBox[3];
        private readonly TextBox[] statDeltas = new TextBox[StatFields.Length];

        internal FrmGearEnhancement(Gear original, Gear current, GearEnhancementRules rules, string gearName)
        {
            this.original = original;
            this.current = current;
            this.rules = rules;
            if (rules.MainPotentialRestriction == null || rules.AdditionalPotentialRestriction == null)
            {
                potentialCatalog = new GearPotentialCatalog(original);
            }
            this.Text = "装备强化预览";
            this.StartPosition = FormStartPosition.CenterParent;
            this.ShowInTaskbar = false;
            this.MinimizeBox = false;
            this.MaximizeBox = false;
            this.AutoScaleMode = AutoScaleMode.Font;
            this.ClientSize = new Size(630, 526);
            this.MinimumSize = new Size(580, 410);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var name = new Label
            {
                Text = $"{gearName}  ({original.ItemID:d8})",
                UseMnemonic = false,
                AutoEllipsis = true,
                Dock = DockStyle.Top,
                Height = 20,
                Margin = new Padding(14, 12, 14, 5),
            };
            root.Controls.Add(name, 0, 0);

            var scrollArea = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
            var body = CreateTable(1);
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.Padding = new Padding(10, 0, 10, 0);
            body.Controls.Add(Group("强化次数", CreateEnhancementControls()), 0, 0);
            body.Controls.Add(CreatePotentialControls(), 0, 1);
            body.Controls.Add(Group("属性增减", CreateStatControls()), 0, 2);
            scrollArea.Controls.Add(body);
            root.Controls.Add(scrollArea, 0, 1);

            var footer = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(10, 5, 10, 8),
                WrapContents = false,
            };
            var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel, TabIndex = 1 };
            var apply = new Button
            {
                Text = "应用预览",
                AutoSize = true,
                TabIndex = 0,
                Enabled = stars.Enabled || scrollUsed.Enabled || mainGrade.Enabled || additionalGrade.Enabled,
            };
            apply.Click += Apply_Click;
            footer.Controls.Add(cancel);
            footer.Controls.Add(apply);
            root.Controls.Add(footer, 0, 2);

            this.Controls.Add(root);
            this.AcceptButton = apply;
            this.CancelButton = cancel;
        }

        internal Gear PreviewGear { get; private set; }

        private TableLayoutPanel CreateEnhancementControls()
        {
            var table = CreateTable(4);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

            stars.AccessibleName = "星之力";
            stars.Maximum = Math.Max(rules.MaxStars, current.Star);
            stars.Value = Math.Max(0, current.Star);
            stars.Enabled = rules.StarRestriction == null;
            stars.Dock = DockStyle.Fill;
            table.Controls.Add(AlignedLabel("星之力"), 0, 0);
            table.Controls.Add(stars, 1, 0);
            var starHint = AlignedLabel(rules.StarRestriction ?? $"上限 {rules.MaxStars} 星");
            table.Controls.Add(starHint, 2, 0);
            table.SetColumnSpan(starHint, 2);

            bool canScroll = rules.ScrollRestriction == null;
            scrollUsed.AccessibleName = "已用卷轴";
            scrollRemaining.AccessibleName = "剩余次数";
            scrollUsed.Text = current.ScrollUp.ToString(CultureInfo.CurrentCulture);
            scrollRemaining.Text = GetStat(current, GearPropType.tuc).ToString(CultureInfo.CurrentCulture);
            scrollUsed.Enabled = scrollRemaining.Enabled = canScroll;
            scrollUsed.Dock = scrollRemaining.Dock = DockStyle.Fill;
            table.Controls.Add(AlignedLabel("已用卷轴"), 0, 1);
            table.Controls.Add(scrollUsed, 1, 1);
            table.Controls.Add(AlignedLabel("剩余次数"), 2, 1);
            table.Controls.Add(scrollRemaining, 3, 1);
            string scrollNote = rules.ScrollRestriction ?? rules.ScrollHint;
            if (scrollNote != null)
            {
                var scrollHint = AlignedLabel(scrollNote);
                table.Controls.Add(scrollHint, 0, 2);
                table.SetColumnSpan(scrollHint, 4);
            }

            return table;
        }

        private TableLayoutPanel CreatePotentialControls()
        {
            var table = CreateTable(2);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            table.Controls.Add(Group("潜能",
                CreatePotentialSection(mainGrade, mainOptions, current.Grade, current.Options, rules.MainPotentialRestriction, false)), 0, 0);
            table.Controls.Add(Group("附加潜能",
                CreatePotentialSection(additionalGrade, additionalOptions, current.AdditionGrade,
                    current.AdditionalOptions, rules.AdditionalPotentialRestriction, true)), 1, 0);
            return table;
        }

        private TableLayoutPanel CreatePotentialSection(ComboBox grade, ComboBox[] options, GearGrade initialGrade,
            Potential[] initialOptions, string restriction, bool additional)
        {
            var table = CreateTable(2);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bool hasData = potentialCatalog?.HasData == true;
            bool hasTrackOptions = false;

            grade.DropDownStyle = ComboBoxStyle.DropDownList;
            grade.AccessibleName = additional ? "附加潜能等级" : "潜能等级";
            grade.Dock = DockStyle.Fill;
            foreach (var rank in PotentialGrades)
            {
                bool hasOptions = restriction == null && hasData && rank.Grade != GearGrade.C &&
                    potentialCatalog.GetOptions(rank.Grade, additional).Count > 0;
                hasTrackOptions |= hasOptions;
                if (rank.Grade == GearGrade.C || rank.Grade == initialGrade || hasOptions)
                    grade.Items.Add(rank);
                if (rank.Grade == initialGrade)
                    grade.SelectedItem = rank;
            }
            string unavailable = restriction ?? (!hasData ? "缺少潜能词条数据，当前为只读。"
                : !hasTrackOptions ? "此装备在当前数据中没有可选词条。" : null);
            bool canEdit = unavailable == null;
            grade.Enabled = canEdit;
            table.Controls.Add(AlignedLabel("等级"), 0, 0);
            table.Controls.Add(grade, 1, 0);

            for (int i = 0; i < options.Length; i++)
            {
                var label = AlignedLabel($"第 {i + 1} 条");
                var option = new ComboBox
                {
                    AccessibleName = (additional ? "附加潜能" : "潜能") + label.Text,
                    Dock = DockStyle.Fill,
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    MaxDropDownItems = 12,
                };
                option.DropDown += FitPotentialDropDown;
                table.Controls.Add(label, 0, i + 1);
                table.Controls.Add(option, 1, i + 1);
                options[i] = option;
            }
            PopulatePotentialOptions(options, initialGrade, initialOptions, initialOptions, additional, canEdit);

            if (canEdit)
            {
                var drafts = new Dictionary<GearGrade, Potential[]>();
                GearGrade shownGrade = initialGrade;
                grade.SelectedIndexChanged += (_, _) =>
                {
                    if (grade.SelectedItem is not PotentialRank rank)
                        return;

                    var previous = new Potential[options.Length];
                    for (int i = 0; i < options.Length; i++)
                        previous[i] = GetSelectedPotential(options[i]);

                    drafts[shownGrade] = previous;
                    shownGrade = rank.Grade;
                    var preferred = drafts.TryGetValue(shownGrade, out var saved) ? saved : previous;
                    PopulatePotentialOptions(options, shownGrade, preferred,
                        shownGrade == initialGrade && shownGrade != GearGrade.C ? initialOptions : null, additional, true);
                };
            }
            else
            {
                var hint = AlignedLabel(unavailable);
                hint.MaximumSize = new Size(250, 0);
                table.Controls.Add(hint, 0, options.Length + 1);
                table.SetColumnSpan(hint, 2);
            }

            return table;
        }

        private void PopulatePotentialOptions(ComboBox[] inputs, GearGrade grade, Potential[] preferred,
            Potential[] originalOptions, bool additional, bool canEdit)
        {
            bool canChoose = canEdit && grade > GearGrade.C && grade <= GearGrade.SS;
            IReadOnlyList<Potential> exact = canChoose
                ? potentialCatalog.GetOptions(grade, additional)
                : Array.Empty<Potential>();
            GearGrade lowerGrade = (GearGrade)((int)grade - 1);
            IReadOnlyList<Potential> lower = canChoose
                ? potentialCatalog.GetOptions(lowerGrade, additional)
                : Array.Empty<Potential>();
            string lowerLabel = lowerGrade == GearGrade.C ? "普通" : $"{lowerGrade} 级";

            for (int i = 0; i < inputs.Length; i++)
            {
                var input = inputs[i];
                var originalOption = originalOptions?[i];
                var requested = preferred[i];
                input.BeginUpdate();
                input.Items.Clear();
                input.Items.Add(new PotentialChoice(null, canChoose && exact.Count == 0 && (i == 0 || lower.Count == 0)
                    ? "无可选词条" : "空"));

                AddPotentialChoices(input, exact, requested, originalOption);
                if (i != 0)
                    AddPotentialChoices(input, lower, requested, originalOption, lowerLabel);

                if (originalOption != null && FindPotentialIndex(input, originalOption) < 0)
                    input.Items.Add(new PotentialChoice(originalOption, null, canChoose ? "原有" : null));

                input.SelectedIndex = Math.Max(0, FindPotentialIndex(input, requested));
                input.Enabled = canChoose && input.Items.Count > 1;
                input.EndUpdate();
            }
        }

        private static void AddPotentialChoices(ComboBox input, IReadOnlyList<Potential> choices, Potential preferred,
            Potential original, string label = null)
        {
            foreach (var candidate in choices)
            {
                var value = SamePotential(original, candidate) ? original
                    : SamePotential(preferred, candidate) ? preferred
                    : candidate;
                input.Items.Add(new PotentialChoice(value, null, label));
            }
        }

        private static int FindPotentialIndex(ComboBox input, Potential value)
        {
            for (int i = 0; i < input.Items.Count; i++)
            {
                if (input.Items[i] is PotentialChoice choice && SamePotential(choice.Value, value))
                    return i;
            }
            return -1;
        }

        private static bool SamePotential(Potential first, Potential second)
        {
            return ReferenceEquals(first, second) || first != null && second != null && first.code > 0 &&
                first.code == second.code && string.Equals(first.ConvertSummary(), second.ConvertSummary(), StringComparison.Ordinal);
        }

        private static Potential GetSelectedPotential(ComboBox input)
        {
            return (input.SelectedItem as PotentialChoice)?.Value;
        }

        private static void FitPotentialDropDown(object sender, EventArgs e)
        {
            var input = (ComboBox)sender;
            int width = input.Width;
            foreach (var choice in input.Items)
                width = Math.Max(width, TextRenderer.MeasureText(choice.ToString(), input.Font).Width + SystemInformation.VerticalScrollBarWidth);
            input.DropDownWidth = Math.Min(width, Screen.FromControl(input).WorkingArea.Width);
        }

        private TableLayoutPanel CreateStatControls()
        {
            var table = CreateTable(6);
            for (int col = 0; col < table.ColumnCount; col += 2)
            {
                table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            }

            bool canEdit = rules.StarRestriction == null || rules.ScrollRestriction == null;
            var hint = AlignedLabel(canEdit
                ? "星级和卷轴对应的属性变化，请填写相对原装备的增减值。"
                : "属性增减仅适用于可进行星之力或卷轴强化的装备。");
            table.Controls.Add(hint, 0, 0);
            table.SetColumnSpan(hint, table.ColumnCount);
            for (int i = 0; i < StatFields.Length; i++)
            {
                var (property, label) = StatFields[i];
                long delta = (long)GetStat(current, property) - GetStat(original, property);
                int column = i % 3 * 2;
                int row = i / 3 + 1;
                var input = new TextBox
                {
                    AccessibleName = label + "增减值",
                    Dock = DockStyle.Fill,
                    Enabled = canEdit,
                    Text = delta.ToString("+0;-0;0", CultureInfo.CurrentCulture),
                };
                table.Controls.Add(AlignedLabel(label), column, row);
                table.Controls.Add(input, column + 1, row);
                statDeltas[i] = input;
            }
            return table;
        }

        private void Apply_Click(object sender, EventArgs e)
        {
            int selectedStars = decimal.ToInt32(stars.Value);
            if (stars.Enabled && selectedStars > rules.MaxStars && selectedStars != original.Star)
            {
                ShowValidationError(stars, $"星之力最多可设为 {rules.MaxStars} 星。");
                return;
            }

            var updated = (Gear)original.Clone();
            if (stars.Enabled)
                updated.Star = selectedStars;
            if (scrollUsed.Enabled)
            {
                if (!TryReadCount(scrollUsed, "已用卷轴", out int used) ||
                    !TryReadCount(scrollRemaining, "剩余次数", out int remaining))
                    return;

                updated.ScrollUp = used;
                updated.Props[GearPropType.tuc] = remaining;
            }

            for (int i = 0; i < StatFields.Length; i++)
            {
                var (property, label) = StatFields[i];
                var input = statDeltas[i];
                if (!input.Enabled)
                    continue;
                if (!long.TryParse(input.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out long delta))
                {
                    ShowValidationError(input, $"{label}增减值必须是整数。");
                    return;
                }

                if (delta == 0)
                    continue;

                try
                {
                    updated.Props[property] = checked((int)(GetStat(original, property) + delta));
                }
                catch (OverflowException)
                {
                    ShowValidationError(input, $"{label}调整后的数值超出范围。");
                    return;
                }
            }

            updated.Grade = ApplyPotentialSelection(mainGrade, mainOptions, current.Grade, current.Options, updated.Options);
            updated.AdditionGrade = ApplyPotentialSelection(additionalGrade, additionalOptions, current.AdditionGrade,
                current.AdditionalOptions, updated.AdditionalOptions);

            PreviewGear = updated;
            this.DialogResult = DialogResult.OK;
        }

        private bool TryReadCount(TextBox input, string label, out int count)
        {
            if (int.TryParse(input.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out count) && count >= 0)
                return true;

            ShowValidationError(input, $"{label}必须是非负整数。");
            return false;
        }

        private void ShowValidationError(Control control, string message)
        {
            MessageBox.Show(this, message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            control.Focus();
            if (control is TextBox input)
                input.SelectAll();
        }

        private static GearGrade ApplyPotentialSelection(ComboBox grade, ComboBox[] slots, GearGrade currentGrade,
            Potential[] currentOptions, Potential[] destination)
        {
            if (!grade.Enabled || grade.SelectedItem is not PotentialRank rank)
            {
                Array.Copy(currentOptions, destination, destination.Length);
                return currentGrade;
            }

            for (int i = 0; i < slots.Length; i++)
                destination[i] = GetSelectedPotential(slots[i]);
            return rank.Grade;
        }

        private static int GetStat(Gear gear, GearPropType property)
        {
            return gear.Props.TryGetValue(property, out int value) ? value : 0;
        }

        private sealed class PotentialRank
        {
            private readonly string label;

            public PotentialRank(GearGrade grade, string label)
            {
                this.Grade = grade;
                this.label = label;
            }

            public GearGrade Grade { get; }

            public override string ToString() => label;
        }

        private sealed class PotentialChoice
        {
            private readonly string label;

            public PotentialChoice(Potential value, string emptyLabel, string prefix = null)
            {
                this.Value = value;
                if (value == null)
                {
                    label = emptyLabel;
                    return;
                }

                string summary = value.ConvertSummary();
                label = string.IsNullOrWhiteSpace(summary) ? $"词条 {value.code:d6}" : summary;
                if (!string.IsNullOrWhiteSpace(summary) && value.code > 0)
                    label += $"  ({value.code:d6})";
                if (prefix != null)
                    label = $"{prefix} · {label}";
            }

            public Potential Value { get; }

            public override string ToString() => label;
        }

        private static Label AlignedLabel(string text)
        {
            return new Label { Text = text, UseMnemonic = false, AutoSize = true, Anchor = AnchorStyles.Left };
        }

        private static GroupBox Group(string title, Control content)
        {
            var group = new GroupBox
            {
                Text = title,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
            };
            group.Controls.Add(content);
            return group;
        }

        private static TableLayoutPanel CreateTable(int columnCount)
        {
            return new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = columnCount,
                Dock = DockStyle.Top,
            };
        }
    }
}

