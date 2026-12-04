using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace Metal_Code
{
    public class ImportRow : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnChanged(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));

        public ImportLeaf Leaf = null!;
        public int Multiplier;
        public int BestScore;

        // ⭐ Свойство, а не поле — иначе привязка не работает
        public string NodePath { get; set; } = "";
        public List<string> Candidates { get; set; } = new();

        private string? _selected;
        public string? SelectedTitle
        {
            get => _selected;
            set { _selected = value; OnChanged(nameof(SelectedTitle)); }
        }

        public string RequestTitle => Leaf.Title;
        public int PerUnit => Leaf.Count;

        /// Реально сопоставленная деталь раскладки (null, если не сопоставлено)
        public string? ResolvedTitle { get; private set; }
        public void SetResolved(string? title) { ResolvedTitle = title; OnChanged(nameof(ResolvedTitle)); }

        private int _total, _groupTotal, _cut, _delta;
        /// Вклад этой строки (этого узла) в общий расход
        public int Total { get => _total; set { _total = value; OnChanged(nameof(Total)); } }
        /// Суммарный расход детали по ВСЕМ узлам дерева
        public int GroupTotal { get => _groupTotal; set { _groupTotal = value; OnChanged(nameof(GroupTotal)); } }
        public int CutCount { get => _cut; set { _cut = value; OnChanged(nameof(CutCount)); } }
        /// Расхождение по детали в целом (одинаково у всех строк одной детали)
        public int Delta { get => _delta; set { _delta = value; OnChanged(nameof(Delta)); } }

        private string _status = "";
        public string StatusText { get => _status; set { _status = value; OnChanged(nameof(StatusText)); } }
    }

    public class AssemblyImportWindow : Window
    {
        private const string None = "— не сопоставлено —";

        private readonly ImportModel _model;
        private readonly List<Part> _sources;
        private readonly List<string> _metals;
        private readonly List<ImportRow> _rows = new();
        private readonly Dictionary<string, Part> _byTitle = new();
        private DataGrid _grid = null!;
        private TextBlock _summary = null!;

        public AssemblyImportWindow(ImportModel model, List<Part> sources)
        {
            _model = model;
            _sources = sources;
            _metals = MainWindow.M.Metals.Where(m => m.Name != null).Select(m => m.Name!).ToList();

            foreach (var p in sources)
                if (!string.IsNullOrEmpty(p.Title) && !_byTitle.ContainsKey(p.Title!))
                    _byTitle[p.Title!] = p;

            Title = "Восстановление структуры сборок из заявки";
            Width = 1180; Height = 660;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF5));

            BuildUi();
            BuildRows();
            Recompute();
        }

        private void BuildUi()
        {
            var root = new Grid { Margin = new Thickness(10) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            header.Children.Add(new TextBlock
            {
                Text = "Сопоставьте детали заявки с нарезанными деталями из раскладок.",
                FontWeight = FontWeights.Bold,
                FontSize = 14
            });
            header.Children.Add(new TextBlock
            {
                Text = "«В узле» — вклад этой строки; «Всего» — расход детали по всем узлам дерева. " +
                       "Он должен совпадать с «В раскладке». Строки «Проверьте» требуют внимания, «Нет» будут пропущены.",
                FontSize = 11,
                Foreground = Brushes.DimGray,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 0)
            });
            _summary = new TextBlock { Margin = new Thickness(0, 6, 0, 0), FontSize = 12, Foreground = Brushes.SteelBlue };
            header.Children.Add(_summary);
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            _grid = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                FontSize = 12,
                ItemsSource = _rows
            };

            _grid.Columns.Add(new DataGridTextColumn { Header = "Статус", Width = 75, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.StatusText)) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "Деталь (заявка)", Width = 200, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.RequestTitle)) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "Узел", Width = 170, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.NodePath)) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "На 1 сборку", Width = 80, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.PerUnit)) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "В узле", Width = 60, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.Total)) });

            var comboFactory = new FrameworkElementFactory(typeof(ComboBox));
            comboFactory.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(nameof(ImportRow.Candidates)));
            comboFactory.SetBinding(ComboBox.SelectedItemProperty,
                new Binding(nameof(ImportRow.SelectedTitle)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            comboFactory.SetValue(ComboBox.IsTextSearchEnabledProperty, true);
            comboFactory.SetValue(ComboBox.MarginProperty, new Thickness(2));
            _grid.Columns.Add(new DataGridTemplateColumn
            {
                Header = "Деталь в раскладке",
                Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                CellTemplate = new DataTemplate { VisualTree = comboFactory }
            });

            _grid.Columns.Add(new DataGridTextColumn { Header = "Всего", Width = 60, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.GroupTotal)) });
            _grid.Columns.Add(new DataGridTextColumn { Header = "В раскладке", Width = 80, IsReadOnly = true, Binding = new Binding(nameof(ImportRow.CutCount)) });

            // ⭐ Колонка Δ: зелёный при совпадении, красный при расхождении
            var deltaStyle = new Style(typeof(DataGridCell));
            deltaStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Red));
            deltaStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Bold));
            var deltaOk = new DataTrigger { Binding = new Binding(nameof(ImportRow.Delta)) };
            deltaOk.Value = 0;                       // ← Value присваивается отдельно, а не FallbackValue
            deltaOk.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Green));
            deltaStyle.Triggers.Add(deltaOk);
            _grid.Columns.Add(new DataGridTextColumn
            {
                Header = "Δ",
                Width = 55,
                IsReadOnly = true,
                Binding = new Binding(nameof(ImportRow.Delta)),
                CellStyle = deltaStyle
            });

            // ⭐ Триггеры строк: Value задаётся явно, FallbackValue здесь не работает
            var rowStyle = new Style(typeof(DataGridRow));
            var tNo = new DataTrigger { Binding = new Binding(nameof(ImportRow.StatusText)) };
            tNo.Value = "Нет";
            tNo.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.Red));
            rowStyle.Triggers.Add(tNo);
            var tReview = new DataTrigger { Binding = new Binding(nameof(ImportRow.StatusText)) };
            tReview.Value = "Проверьте";
            tReview.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.DarkOrange));
            rowStyle.Triggers.Add(tReview);
            _grid.RowStyle = rowStyle;

            Grid.SetRow(_grid, 1);
            root.Children.Add(_grid);

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var fit = new Button { Content = "Подогнать количество изделий", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 10, 0) };
            fit.Click += (_, _) => FitRootCounts();
            var ok = new Button { Content = "Импортировать", Padding = new Thickness(16, 4, 16, 4), FontWeight = FontWeights.Bold };
            ok.Click += (_, _) => { DialogResult = true; Close(); };
            var cancel = new Button { Content = "Отмена", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(8, 0, 0, 0) };
            cancel.Click += (_, _) => { DialogResult = false; Close(); };
            footer.Children.Add(fit); footer.Children.Add(ok); footer.Children.Add(cancel);
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            Content = root;
        }

        private void Walk(ImportNode node, int multiplier, string path)
        {
            int m = multiplier * Math.Max(1, node.Count);
            string p = string.IsNullOrEmpty(path) ? node.Title : path + " / " + node.Title;
            foreach (var leaf in node.Leaves)
                _rows.Add(new ImportRow { Leaf = leaf, Multiplier = m, NodePath = p });
            foreach (var child in node.Children) Walk(child, m, p);
        }

        private void BuildRows()
        {
            foreach (var r in _model.Roots) Walk(r, 1, "");

            foreach (var row in _rows)
            {
                var keys = TitleMatcher.KeysFor(row.Leaf.Title, _model, _metals);
                var alias = TitleMatcher.FindAlias(row.Leaf.Title, _model, _metals);

                var scored = new List<(string Title, int Score)>();
                foreach (var p in _sources)
                {
                    if (string.IsNullOrEmpty(p.Title)) continue;
                    string n = TitleMatcher.Normalize(p.Title, _metals);
                    int best = keys.Max(k => TitleMatcher.Score(k, n));
                    if (best <= 0) continue;
                    if (alias != null)
                    {
                        if (!string.IsNullOrEmpty(alias.Material) && p.Metal != null &&
                            p.Metal.Contains(alias.Material, StringComparison.OrdinalIgnoreCase)) best += 5;
                        if (alias.Destiny > 0 && Math.Abs(p.Destiny - alias.Destiny) < 0.01f) best += 5;
                    }
                    scored.Add((p.Title!, Math.Min(100, best)));
                }

                scored = scored.OrderByDescending(s => s.Score).ThenBy(s => s.Title).ToList();
                row.BestScore = scored.Count > 0 ? scored[0].Score : 0;
                row.Candidates = new List<string> { None };
                row.Candidates.AddRange(scored.Take(6).Select(s => s.Title));
                row.Candidates.AddRange(_byTitle.Keys.Except(row.Candidates).OrderBy(x => x));
                row.SelectedTitle = row.BestScore >= 65 && scored.Count > 0 ? scored[0].Title : None;
                row.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(ImportRow.SelectedTitle)) Recompute();
                };
            }
        }

        private void Recompute()
        {
            // 1. Вклад каждой строки и разрешение имени в реальную деталь
            foreach (var row in _rows)
            {
                row.Total = row.Leaf.Count * row.Multiplier;
                string? resolved = row.SelectedTitle != null && row.SelectedTitle != None &&
                                   _byTitle.ContainsKey(row.SelectedTitle) ? row.SelectedTitle : null;
                row.SetResolved(resolved);
                row.CutCount = resolved != null ? _byTitle[resolved].Count : 0;
            }

            // 2. ⭐ Одна деталь может входить в несколько узлов — суммируем по детали
            var groups = _rows.Where(r => r.ResolvedTitle != null)
                              .GroupBy(r => r.ResolvedTitle!)
                              .ToDictionary(g => g.Key, g => g.Sum(r => r.Total));

            int matched = 0, missing = 0, review = 0;
            foreach (var row in _rows)
            {
                if (row.ResolvedTitle == null)
                {
                    row.GroupTotal = 0;
                    row.Delta = row.Total;      // вся потребность не покрыта
                    row.StatusText = "Нет";
                    missing++;
                    continue;
                }
                row.GroupTotal = groups[row.ResolvedTitle];
                row.Delta = row.GroupTotal - row.CutCount;
                row.StatusText = row.BestScore >= 90 ? "OK" : "Проверьте";
                matched++;
                if (row.BestScore < 90) review++;
            }

            int mismatch = groups.Count(kv => kv.Value - _byTitle[kv.Key].Count != 0);
            _summary.Text = $"Позиций: {_rows.Count} · уникальных деталей: {groups.Count} · сопоставлено: {matched} · " +
                            $"требуют проверки: {review} · не найдено: {missing} · расхождений по количеству: {mismatch}";
        }

        /// Подбирает общий множитель количества изделий, если все детали кратны одному числу.
        private void FitRootCounts()
        {
            var ratios = _rows.Where(r => r.ResolvedTitle != null)
                .GroupBy(r => r.ResolvedTitle!)
                .Select(g => new { Assigned = g.Sum(r => r.Total), Cut = _byTitle[g.Key].Count })
                .Where(x => x.Assigned > 0 && x.Cut > 0 && x.Cut % x.Assigned == 0)
                .Select(x => x.Cut / x.Assigned)
                .ToList();

            if (ratios.Count == 0)
            {
                MessageBox.Show("Не удалось подобрать множитель: количества не кратны.",
                    "Подгонка", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int k = ratios.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key;
            if (k == 1)
            {
                MessageBox.Show("Количество изделий уже соответствует раскладкам.",
                    "Подгонка", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var r in _model.Roots) r.Count *= k;

            var byLeaf = _rows.ToDictionary(r => r.Leaf);
            void Refresh(ImportNode node, int mult)
            {
                int m = mult * Math.Max(1, node.Count);
                foreach (var leaf in node.Leaves)
                    if (byLeaf.TryGetValue(leaf, out var row)) row.Multiplier = m;
                foreach (var ch in node.Children) Refresh(ch, m);
            }
            foreach (var r in _model.Roots) Refresh(r, 1);

            Recompute();
            MessageBox.Show($"Количество корневых изделий увеличено в {k} раз.",
                "Подгонка", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// Строит дерево Assembly по подтверждённому сопоставлению.
        public ObservableCollection<Assembly> BuildResult(out int skipped)
        {
            int skippedLocal = 0;                       // ← обычная локальная переменная, её захватывать можно
            var map = _rows.ToDictionary(r => r.Leaf);
            var roots = new ObservableCollection<Assembly>();

            Assembly Convert(ImportNode node)
            {
                var a = new Assembly
                {
                    Title = node.Title,
                    Count = node.Count,
                    Weld = node.Weld,
                    Type = node.Type,
                    Ral = node.Ral,
                    Structure = node.Structure
                };
                if (node.TypeId != Guid.Empty) a.TypeId = node.TypeId;

                foreach (var leaf in node.Leaves)
                {
                    if (!map.TryGetValue(leaf, out var row)) { skippedLocal++; continue; }

                    if (row.SelectedTitle == null || row.SelectedTitle == None ||
                        !_byTitle.TryGetValue(row.SelectedTitle, out var src))
                    {
                        skippedLocal++;
                        continue;
                    }

                    a.Particles.Add(new Particle
                    {
                        Title = src.Title,
                        Count = leaf.Count,
                        ImageBytes = src.ImageBytes,
                        Mass = src.Mass,
                        Square = AssemblyWindow.GetGeometricSquare(src)
                    });
                }

                foreach (var child in node.Children) a.SubAssemblies.Add(Convert(child));
                return a;
            }

            foreach (var r in _model.Roots) roots.Add(Convert(r));

            skipped = skippedLocal;                     // ← единственное присваивание out-параметру
            return roots;
        }
    }
}