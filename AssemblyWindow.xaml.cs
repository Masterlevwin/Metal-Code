using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Metal_Code
{
    /// <summary>
    /// Логика взаимодействия для AssemblyWindow.xaml
    /// </summary>
    public partial class AssemblyWindow : Window, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        public static AssemblyWindow A = new();

        public ObservableCollection<Part> CurrentParts { get; set; } = new();
        public ObservableCollection<Part> CurrentBaskets { get; set; } = new();
        public ObservableCollection<Assembly> Assemblies { get; set; } = new();

        // Все узлы дерева (корни + все потомки)
        public IEnumerable<Assembly> AllNodes => Assemblies.SelectMany(r => r.SelfAndDescendants());

        // Подавление пересчёта работ при массовом изменении свойств
        private bool _suppressWorksRecalc = false;

        // === Свойства для нераспределенных деталей ===
        private string _looseWeld = "";
        public string LooseWeld
        {
            get => _looseWeld;
            set { if (_looseWeld != value) { _looseWeld = value; OnPropertyChanged(); Set_WorksPrice(); } }
        }

        private string _looseWeldType = "одн";
        public string LooseWeldType
        {
            get => _looseWeldType;
            set { if (_looseWeldType != value) { _looseWeldType = value; OnPropertyChanged(); Set_WorksPrice(); } }
        }

        private string _looseRal = "";
        public string LooseRal
        {
            get => _looseRal;
            set { if (_looseRal != value) { _looseRal = value; OnPropertyChanged(); Set_WorksPrice(); } }
        }

        private string _looseStructure = "глян";
        public string LooseStructure
        {
            get => _looseStructure;
            set { if (_looseStructure != value) { _looseStructure = value; OnPropertyChanged(); Set_WorksPrice(); } }
        }

        private float _looseMass;
        public float LooseMass
        {
            get => _looseMass;
            set { if (_looseMass != value) { _looseMass = value; OnPropertyChanged(); } }
        }

        private float _looseSquare;
        public float LooseSquare
        {
            get => _looseSquare;
            set { if (_looseSquare != value) { _looseSquare = value; OnPropertyChanged(); } }
        }

        private float _looseWeldPrice;
        public float LooseWeldPrice
        {
            get => _looseWeldPrice;
            set { if (_looseWeldPrice != value) { _looseWeldPrice = value; OnPropertyChanged(); } }
        }

        private float _loosePaintPrice;
        public float LoosePaintPrice
        {
            get => _loosePaintPrice;
            set { if (_loosePaintPrice != value) { _loosePaintPrice = value; OnPropertyChanged(); } }
        }

        private string _looseDescription = "";
        public string LooseDescription
        {
            get => _looseDescription;
            set { if (_looseDescription != value) { _looseDescription = value; OnPropertyChanged(); } }
        }

        //сварка
        public string[] Types { get; set; } = { "одн", "дву" };
        public Dictionary<string, Dictionary<float, float>> WeldDict = new()
        {
            ["ст3"] = new Dictionary<float, float>() { [1] = 10, [3] = 8, [10] = 7, [100] = 5 },
            ["09г2с"] = new Dictionary<float, float>() { [1] = 10, [3] = 8, [10] = 7, [100] = 5 },
            ["хк"] = new Dictionary<float, float>() { [1] = 10, [3] = 8, [10] = 7, [100] = 5 },
            ["цинк"] = new Dictionary<float, float>() { [1] = 15, [3] = 12, [10] = 11, [100] = 7 },
            ["aisi430"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi430шлиф"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi430зерк"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi304"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi304шлиф"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi304зерк"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi321"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi316"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["aisi201"] = new Dictionary<float, float>() { [1] = 20, [3] = 17, [10] = 15, [100] = 10 },
            ["амг2"] = new Dictionary<float, float>() { [1] = 30, [3] = 27, [10] = 25, [100] = 20 },
            ["амг5"] = new Dictionary<float, float>() { [1] = 30, [3] = 27, [10] = 25, [100] = 20 },
            ["амг6"] = new Dictionary<float, float>() { [1] = 30, [3] = 27, [10] = 25, [100] = 20 },
            ["д16АМ"] = new Dictionary<float, float>() { [1] = 30, [3] = 27, [10] = 25, [100] = 20 },
            ["д16АТ"] = new Dictionary<float, float>() { [1] = 30, [3] = 27, [10] = 25, [100] = 20 },
            ["рифл"] = new Dictionary<float, float>() { [1] = 30, [3] = 27, [10] = 25, [100] = 20 }
        };

        //окраска
        public string[] Structures { get; set; } = { "глян", "мат", "шагр", "муар" };

        public AssemblyWindow()
        {
            InitializeComponent();
            A = this;
            DataContext = this;

            Assemblies.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null)
                    foreach (Assembly a in e.NewItems) a.SetParent(null);
            };
        }

        // ============ Служебные методы дерева ============

        // Восстанавливает ссылки Parent по всему дереву.
        // Обязательно после загрузки файла (LoadProduct подменяет коллекцию Assemblies
        // через инициализатор, и подписка конструктора на неё не действует).
        // Защищён от циклов в повреждённых файлах.
        private void RebuildParentLinks()
        {
            var visited = new HashSet<Assembly>(ReferenceEqualityComparer.Instance);
            foreach (var root in Assemblies)
            {
                root.SetParent(null);
                var stack = new Stack<Assembly>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    var n = stack.Pop();
                    if (!visited.Add(n)) continue;
                    if (n.TypeId == Guid.Empty) n.TypeId = Guid.NewGuid();
                    foreach (var p in n.Particles) p.SetOwner(n);
                    foreach (var s in n.SubAssemblies) { s.SetParent(n); stack.Push(s); }
                    n.NotifyHierarchyChanged();
                }
            }
        }

        // Суммарный расход листовых деталей по всему дереву: Title -> штук
        private Dictionary<string, int> ComputeAssignedCounts()
        {
            var acc = new Dictionary<string, int>();
            foreach (var root in Assemblies)
                foreach (var kv in root.GetLeafUsagePerUnit())
                    acc[kv.Key] = (acc.TryGetValue(kv.Key, out int v) ? v : 0) + kv.Value * root.Count;
            return acc;
        }

        public void RefreshCurrentPartsUI()
        {
            RebuildParentLinks();
            ClearTypeHighlight();

            // запоминаем выделение, чтобы его можно было переиспользовать для другого узла
            var selectedPartTitles = PartsList?.SelectedItems.OfType<Part>().Select(p => p.Title ?? "").ToList() ?? new();
            var selectedBasketTitles = BasketsList?.SelectedItems.OfType<Part>().Select(p => p.Title ?? "").ToList() ?? new();

            var assignedCounts = ComputeAssignedCounts();

            var originalItems = MainWindow.M.Parts.ToList();
            CurrentParts.Clear();
            foreach (var original in originalItems.OrderBy(p => p.Title))
            {
                string title = original.Title ?? string.Empty;
                int assigned = assignedCounts.TryGetValue(title, out int count) ? count : 0;
                int poolCount = IsStructureMode ? original.Count : Math.Max(0, original.Count - assigned);
                CurrentParts.Add(new Part
                {
                    Title = original.Title,
                    Count = poolCount,
                    ImageBytes = original.ImageBytes,
                    Metal = original.Metal,
                    Destiny = original.Destiny,
                    Description = original.Description,
                    Accuracy = original.Accuracy,
                    Price = original.Price,
                    Mass = original.Mass,
                    Way = original.Way,
                    PropsDict = original.PropsDict
                });
            }

            var originalBaskets = MainWindow.M.BasketControls.Select(b => b.Basket).ToList();
            CurrentBaskets.Clear();
            foreach (var original in originalBaskets.OrderBy(p => p.Title))
            {
                string title = original.Title ?? string.Empty;
                int assigned = assignedCounts.TryGetValue(title, out int count) ? count : 0;
                int poolCount = IsStructureMode ? original.Count : Math.Max(0, original.Count - assigned);
                CurrentBaskets.Add(new Part
                {
                    Title = original.Title,
                    Count = poolCount,
                    ImageBytes = original.ImageBytes,
                    Metal = original.Metal,
                    Destiny = original.Destiny,
                    Description = original.Description,
                    Accuracy = original.Accuracy,
                    Price = original.Price,
                    Mass = original.Mass,
                    Way = original.Way,
                    PropsDict = original.PropsDict,
                    FixedPrice = original.FixedPrice,
                    IsFixed = original.IsFixed
                });
            }

            RestorePartsSelection(selectedPartTitles, selectedBasketTitles);

            CheckAssemblies();
            RefreshBom();
            RefreshNodeTypes();
            _structureDirty = true;
            UpdateApplyState();
        }

        private void RestorePartsSelection(List<string> partTitles, List<string> basketTitles)
        {
            if (PartsList == null || BasketsList == null) return;
            _syncingSelection = true;
            try
            {
                PartsList.SelectedItems.Clear();
                BasketsList.SelectedItems.Clear();
                if (partTitles.Count > 0)
                    foreach (var p in CurrentParts.Where(p => partTitles.Contains(p.Title ?? "")).ToList())
                        PartsList.SelectedItems.Add(p);
                else if (basketTitles.Count > 0)
                    foreach (var b in CurrentBaskets.Where(b => basketTitles.Contains(b.Title ?? "")).ToList())
                        BasketsList.SelectedItems.Add(b);
            }
            finally { _syncingSelection = false; }
            UpdateSelectionState();
        }

        private bool _isSyncing;

        /// Вызывается из сеттеров модели
        public void OnNodeChanged(Assembly? node)
        {
            if (_isSyncing || node == null) return;
            SyncType(node);
            Set_WorksPrice();
        }

        /// Вызывается из обработчиков UI после изменения состава узла
        public void SyncType(Assembly? source)
        {
            if (_isSyncing || source == null || source.TypeId == Guid.Empty) return;
            _isSyncing = true;
            try
            {
                var done = new HashSet<Guid>();
                for (var node = source; node != null; node = node.Parent)
                {
                    if (node.TypeId == Guid.Empty || !done.Add(node.TypeId)) continue;
                    var targets = AllNodes.Where(x => x.TypeId == node.TypeId && !ReferenceEquals(x, node)).ToList();
                    foreach (var t in targets) CopyComposition(node, t);
                }
            }
            finally { _isSyncing = false; }
        }

        private static Particle CloneParticle(Particle p) => new()
        {
            Title = p.Title,
            Count = p.Count,
            ImageBytes = p.ImageBytes,
            Mass = p.Mass,
            Square = p.Square
        };

        // Вызывать только при _isSyncing = true
        private static Assembly DeepClone(Assembly src)
        {
            var copy = new Assembly
            {
                Title = src.Title,
                Count = src.Count,
                TypeId = src.TypeId,
                Weld = src.Weld,
                Type = src.Type,
                Ral = src.Ral,
                Structure = src.Structure
            };
            foreach (var p in src.Particles) copy.Particles.Add(CloneParticle(p));
            foreach (var s in src.SubAssemblies) copy.SubAssemblies.Add(DeepClone(s));
            return copy;
        }

        // Копирует состав, сохраняя Count и TypeId цели. Вызывать только при _isSyncing = true
        private static void CopyComposition(Assembly src, Assembly dst)
        {
            if (ReferenceEquals(src, dst)) return;
            dst.Particles.Clear();
            dst.SubAssemblies.Clear();
            dst.Title = src.Title;
            dst.Weld = src.Weld; dst.Type = src.Type; dst.Ral = src.Ral; dst.Structure = src.Structure;
            foreach (var p in src.Particles) dst.Particles.Add(CloneParticle(p));
            foreach (var s in src.SubAssemblies) dst.SubAssemblies.Add(DeepClone(s));
        }

        private void DuplicateAssembly(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not Assembly src) return;

            Assembly copy;
            _isSyncing = true;
            try { copy = DeepClone(src); }
            finally { _isSyncing = false; }

            copy.TypeId = Guid.NewGuid();            // независимый тип
            copy.Title = $"{src.Title} (копия)";

            if (src.Parent != null)
            {
                src.Parent.SubAssemblies.Add(copy);
                SyncType(src.Parent);                // новый ребёнок — у всех экземпляров родителя
            }
            else Assemblies.Add(copy);

            RefreshCurrentPartsUI();
            MainWindow.M.StatusBegin(
                $"Создана независимая копия «{copy.Title}». Перетащите её за ручку в нужное место.",
                MainWindow.StatusMessageType.Success);
        }

        private void RefreshNodeTypes()
        {
            var items = AllNodes
                .Where(n => n.Parent != null && n.TypeId != Guid.Empty)
                .GroupBy(n => n.TypeId)
                .Select(g => new NodeTypeItem
                {
                    TypeId = g.Key,
                    Title = g.First().Title,
                    Level = g.Max(n => n.Level),     // ← достаточно обычного Level
                    UsageCount = g.Count()
                })
                .OrderByDescending(t => t.Level)     // глубокие сверху
                .ThenBy(t => t.Title)
                .ToList();

            NodeTypes.Clear();
            foreach (var item in items) NodeTypes.Add(item);
        }

        // ============ Управление сборками ============

        private void AddAssembly(object sender, RoutedEventArgs e) { AddAssembly(); }
        public void AddAssembly()
        {
            Assembly assembly = new();
            assembly.Title += $" {Assemblies.Count + 1}";
            EnsureSortedView(assembly.Particles);
            Assemblies.Add(assembly);
        }

        private void AddSubAssembly(object sender, RoutedEventArgs e)
        {
            if (sender is Button b && b.DataContext is Assembly parent)
            {
                var child = new Assembly { Title = $"Подсборка {parent.SubAssemblies.Count + 1}" };
                EnsureSortedView(child.Particles);
                parent.SubAssemblies.Add(child);
                SyncType(parent);
                RebuildParentLinks();
                ExpandAssemblyItem(parent);
                RefreshCurrentPartsUI();
            }
        }

        private void HideWindow(object sender, CancelEventArgs e)
        {
            var focusedElement = Keyboard.FocusedElement as FrameworkElement;
            if (focusedElement != null)
            {
                var textBinding = focusedElement.GetBindingExpression(TextBox.TextProperty);
                textBinding?.UpdateSource();
            }

            string report = CheckAssemblies();
            if (!report.Contains("Сборки сформированы корректно!"))
            {
                var result = MessageBox.Show(
                    "В сборках обнаружены ошибки (количество деталей превышает доступное или дерево повреждено). " +
                    "Закрыть окно и сохранить текущее (некорректное) состояние?",
                    "Внимание", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.No)
                {
                    e.Cancel = true;
                    return;
                }
            }
            CurrentParts.Clear();
            CurrentBaskets.Clear();
            Hide();
            e.Cancel = true;
        }

        private void SetPicture(object sender, RoutedEventArgs e)
        {
            if (sender is Image image && image.DataContext is Part part && part.ImageBytes != null)
                image.Source = MainWindow.CreateBitmap(part.ImageBytes);
        }

        private void DetachFromCurrentParent(Assembly node)
        {
            if (Assemblies.Contains(node))
            {
                Assemblies.Remove(node);
                node.SetParent(null);
                return;
            }
            if (node.Parent != null && node.Parent.SubAssemblies.Contains(node))
            {
                node.Parent.SubAssemblies.Remove(node);
                node.SetParent(null);
                return;
            }
            foreach (var n in AllNodes.ToList())
                if (n.SubAssemblies.Contains(node)) { n.SubAssemblies.Remove(node); break; }
            node.SetParent(null);
        }

        private void Remove(object sender, RoutedEventArgs e)
        {
            // Сборка / подсборка (работает и из контекстного меню)
            if (sender is FrameworkElement fe && fe.DataContext is Assembly assembly)
            {
                int nested = assembly.SelfAndDescendants().Count() - 1;
                if (nested > 0 || assembly.Particles.Count > 0)
                {
                    string msg = nested > 0
                        ? $"Сборка \"{assembly.Title}\" содержит подсборки ({nested} шт.).\nУдалить вместе со всем содержимым? Детали вернутся в общий список."
                        : $"Удалить сборку \"{assembly.Title}\"? Детали вернутся в общий список.";
                    if (MessageBox.Show(msg, "Удаление сборки", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                        return;
                }
                SyncType(assembly);
                DetachFromCurrentParent(assembly);
                RefreshCurrentPartsUI();
                return;
            }

            // Деталь из сборки любого уровня
            if (sender is FrameworkElement fe2 && fe2.DataContext is Particle particle)
            {
                var owner = particle.Owner ?? AllNodes.FirstOrDefault(n => n.Particles.Contains(particle));
                if (owner != null)
                {
                    owner.Particles.Remove(particle);
                    SyncType(owner);
                    RefreshCurrentPartsUI();
                }
            }
        }

        private void SetAssemblyCount(object sender, RoutedEventArgs e)
        {
            if (sender is not TextBox box || box.DataContext is not Assembly assembly) return;
            if (!int.TryParse(box.Text, out int num) || num <= 0) return;

            // Режим структуры: Count — просто множитель, количества деталей не делятся
            if (IsStructureMode)
            {
                assembly.Count = num;
                RefreshCurrentPartsUI();
                return;
            }

            int old = Math.Max(1, assembly.Count);
            if (num == old) return;
            if (assembly.Particles.Count == 0 && assembly.SubAssemblies.Count == 0)
            {
                assembly.Count = num;
                RefreshCurrentPartsUI();
                return;
            }

            bool isCorrect = assembly.Particles.All(p => (p.Count * old) % num == 0)
                          && assembly.SubAssemblies.All(s => (s.Count * old) % num == 0);
            if (!isCorrect)
            {
                MessageBox.Show("Количество хотя бы одной детали или подсборки не делится нацело на указанное количество сборок!",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                box.Text = old.ToString();
                return;
            }
            foreach (var p in assembly.Particles) p.Count = p.Count * old / num;
            foreach (var s in assembly.SubAssemblies) s.Count = s.Count * old / num;
            assembly.Count = num;
            RefreshCurrentPartsUI();
        }

        private void ParticleCount_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox tb && tb.DataContext is Particle p) SyncType(p.Owner);
            RefreshCurrentPartsUI();
        }

        private void ResetDistribution(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Очистить все сборки и вернуть детали в исходное состояние?",
                "Подтверждение", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                Assemblies.Clear();
                LooseWeld = "";
                LooseRal = "";
                RefreshCurrentPartsUI();
            }
        }

        // ============ Проверка сборок ============

        private void CheckAssemblies(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(CheckAssemblies(), "Проверка целостности сборок",
                MessageBoxButton.OK, MessageBoxImage.Asterisk);
        }
        public string CheckAssemblies()
        {
            RebuildParentLinks();
            string report = "Сборки сформированы со следующими ошибками:\n";
            bool isFakes = false;

            MainWindow.M.LooseParts.Clear();
            List<TextBlock> blocks = FindTextBlock(ParticleStack);
            foreach (TextBlock block in blocks) block.ClearValue(TextBlock.ForegroundProperty);

            var seen = new HashSet<Assembly>(ReferenceEqualityComparer.Instance);
            foreach (var root in Assemblies)
                foreach (var node in root.SelfAndDescendants())
                    if (!seen.Add(node))
                    {
                        report += $"Сборка \"{node.Title}\" встречается в дереве более одного раза!\n";
                        isFakes = true;
                    }

            var manufacturedParts = MainWindow.M.Parts.ToList();
            var purchasedItems = MainWindow.M.BasketControls.Select(b => b.Basket).ToList();
            var allSourceItems = manufacturedParts.Union(purchasedItems).ToList();
            var assignedCounts = ComputeAssignedCounts();

            if (IsStructureMode)
            {
                foreach (var kv in assignedCounts)
                    if (!allSourceItems.Any(p => p.Title == kv.Key))
                    {
                        report += $"Деталь \"{kv.Key}\" из дерева отсутствует в заявке!\n";
                        isFakes = true;
                    }
            }

            if (Assemblies.Count > 0)
            {
                foreach (var sourceItem in allSourceItems)
                {
                    string title = sourceItem.Title ?? string.Empty;
                    int assigned = assignedCounts.TryGetValue(title, out int count) ? count : 0;
                    int remainder = sourceItem.Count - assigned;

                    if (!IsStructureMode && remainder < 0)
                    {
                        var _particles = AllNodes.SelectMany(a => a.Particles).Where(x => x.Title == title);
                        foreach (Particle _particle in _particles)
                        {
                            List<TextBlock> _blocks = FindTextBlock(ParticleStack, title);
                            foreach (TextBlock block in _blocks) block.Foreground = Brushes.Red;
                        }
                        report += $"Общее кол-во \"{sourceItem.Title}\" ({sourceItem.Count} шт) не должно быть меньше, чем их определено в сборках ({assigned} шт)\n";
                        isFakes = true;
                    }
                    else if (remainder > 0)
                    {
                        bool isPurchased = purchasedItems.Any(p => p.Title == title);
                        if (!isPurchased)
                        {
                            MainWindow.M.LooseParts.Add(new Part
                            {
                                Metal = sourceItem.Metal,
                                Destiny = sourceItem.Destiny,
                                Description = sourceItem.Description,
                                Accuracy = sourceItem.Accuracy,
                                Title = sourceItem.Title,
                                Count = remainder,
                                Price = sourceItem.Price,
                                Mass = sourceItem.Mass,
                                Way = sourceItem.Way,
                                ImageBytes = sourceItem.ImageBytes,
                                PropsDict = new Dictionary<int, List<string>>(sourceItem.PropsDict),
                                FixedPrice = sourceItem.FixedPrice,
                                IsFixed = sourceItem.IsFixed,
                                IsHiddenInOffer = sourceItem.IsHiddenInOffer,
                            });
                        }
                    }
                }
            }

            Set_WorksPrice();
            if (!isFakes) report = "Сборки сформированы корректно!";
            return report;
        }

        public static List<TextBlock> FindTextBlock(Visual vis, string? tag = null)
        {
            List<TextBlock> blocks = new();
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(vis); i++)
            {
                Visual child = (Visual)VisualTreeHelper.GetChild(vis, i);
                if (child is TextBlock block && (tag == block.Text || tag is null)
                    && block.Tag?.ToString() == "ParticleTitle") blocks.Add(block);
                blocks.AddRange(FindTextBlock(child, tag));
            }
            return blocks;
        }

        private static void EnsureSortedView(ObservableCollection<Particle> particles)
        {
            var view = CollectionViewSource.GetDefaultView(particles);
            if (view.SortDescriptions.Count == 0)
                view.SortDescriptions.Add(new SortDescription(nameof(Particle.Title), ListSortDirection.Ascending));
        }

        // ============ Расчет стоимости работ ============

        // сделано public, чтобы MainWindow мог считать экземпляры узла
        public static int InstanceCount(Assembly node)
        {
            int m = node.Count, guard = 0;
            for (var p = node.Parent; p != null && guard < 64; p = p.Parent, guard++) m *= p.Count;
            return m;
        }

        // Количество физических деталей в покрасочном скоупе узла (на одну штуку)
        private int PaintScopePieceCountPerUnit(Assembly a)
        {
            int count = a.Particles.Sum(p => p.Count);
            foreach (var sub in a.SubAssemblies)
                if (string.IsNullOrEmpty(sub.Ral))
                    count += PaintScopePieceCountPerUnit(sub) * sub.Count;
            return count;
        }

        public void Set_WorksPrice()
        {
            if (_suppressWorksRecalc) return;

            const float ChamberCapacitySqM = 10.0f;
            const decimal MinLoadPrice = 5000m;
            const decimal MinPiecePrice = 100m;
            const decimal PricePerSqM = 500m;

            RebuildParentLinks();
            var nodes = AllNodes.ToList();

            // 0. Сброс по ВСЕМ узлам дерева, а не только по корням
            foreach (var node in nodes)
            {
                node.Description = string.Empty;
                node.WeldPrice = 0;
                node.WeldPricePerUnit = 0;
                node.PaintPrice = 0;
                node.Square = 0;
                node.Mass = 0;
                node.TotalMass = 0;
                node.TotalSquare = 0;
                node.TotalCostSquare = 0;
            }
            LooseMass = 0;
            LooseSquare = 0;
            LooseWeldPrice = 0;
            LoosePaintPrice = 0;
            LooseDescription = string.Empty;

            // 1. Масса и площадь снизу вверх
            foreach (var root in Assemblies) RollupTotals(root);

            // 2. Нераспределённые детали
            var originalItems = MainWindow.M.Parts.Union(MainWindow.M.BasketControls.Select(b => b.Basket)).ToList();
            var assignedCounts = ComputeAssignedCounts();
            var loosePartsList = new List<(Part part, int count)>();
            foreach (var original in originalItems)
            {
                string title = original.Title ?? string.Empty;
                int assigned = assignedCounts.TryGetValue(title, out int c) ? c : 0;
                int remainder = Math.Max(0, original.Count - assigned);
                if (remainder > 0) loosePartsList.Add((original, remainder));
            }
            foreach (var (part, count) in loosePartsList)
            {
                LooseMass += part.Mass * count;
                LooseSquare += GetGeometricSquare(part) * count;
            }

            // 3. СВАРКА — все узлы дерева
            var weldItems = new List<(float Length, float MaxPricePerUnit, float Multiplier, Assembly? Assembly, bool IsLoose)>();
            foreach (var node in nodes)
            {
                float weldLen = ParserWeld(node.Weld) * InstanceCount(node);
                if (weldLen <= 0) continue;

                var sideRatio = weldLen switch { < 1000 => 1, < 3000 => 3, < 10000 => 10, _ => 100 };
                float maxPrice = -1;
                foreach (var kv in node.GetLeafUsagePerUnit())
                {
                    var part = MainWindow.M.Parts.FirstOrDefault(p => p.Title == kv.Key);
                    if (part?.Metal != null && WeldDict.TryGetValue(part.Metal, out var map)
                        && map.TryGetValue(sideRatio, out float price) && price > maxPrice)
                        maxPrice = price;
                }
                if (maxPrice > 0)
                    weldItems.Add((weldLen, maxPrice, node.Type == "одн" ? 1f : 1.7f, node, false));
            }

            float looseWeldLen = ParserWeld(LooseWeld);
            if (looseWeldLen > 0)
            {
                var sideRatio = looseWeldLen switch { < 1000 => 1, < 3000 => 3, < 10000 => 10, _ => 100 };
                float maxPrice = -1;
                foreach (var (part, _) in loosePartsList)
                    if (part?.Metal != null && WeldDict.TryGetValue(part.Metal, out var priceMap)
                        && priceMap.TryGetValue(sideRatio, out float pricePerUnit) && pricePerUnit > maxPrice)
                        maxPrice = pricePerUnit;
                if (maxPrice > 0)
                    weldItems.Add((looseWeldLen, maxPrice, LooseWeldType == "одн" ? 1f : 1.7f, null, true));
            }

            decimal totalRawWeldCost = 0;
            foreach (var item in weldItems)
                totalRawWeldCost += (decimal)(item.MaxPricePerUnit * 1.5f * item.Length * item.Multiplier);

            decimal minWeldPrice = (decimal)(MainWindow.M.Works.FirstOrDefault(w => w.Name == "Сварка")?.Price ?? 0);
            decimal finalWeldCost = totalRawWeldCost;
            if (minWeldPrice > 0 && finalWeldCost > 0 && finalWeldCost < minWeldPrice)
                finalWeldCost = minWeldPrice;

            foreach (var item in weldItems)
            {
                decimal itemRawCost = (decimal)(item.MaxPricePerUnit * 1.5f * item.Length * item.Multiplier);
                decimal ratio = totalRawWeldCost > 0 ? itemRawCost / totalRawWeldCost : 0;
                decimal assignedCost = finalWeldCost * ratio;

                if (item.IsLoose)
                {
                    LooseWeldPrice = (float)assignedCost;
                    LooseDescription = "Св";
                }
                else if (item.Assembly != null)
                {
                    item.Assembly.WeldPrice = (float)assignedCost;
                    int instances = InstanceCount(item.Assembly);   // ← было item.Assembly.Count
                    item.Assembly.WeldPricePerUnit = instances > 0 ? (float)(assignedCost / instances) : 0;
                    if (!item.Assembly.Description.Contains("Св"))
                        item.Assembly.Description = string.IsNullOrEmpty(item.Assembly.Description) ? "Св" : $"{item.Assembly.Description} + Св";
                }
            }

            // 4. ОКРАСКА — каждый узел со своим Ral красит только собственный скоуп
            var paintItems = new List<(decimal Area, float ChamberArea, int PieceCount, Assembly? Assembly, bool IsLoose)>();
            foreach (var node in nodes)
            {
                if (string.IsNullOrEmpty(node.Ral)) continue;

                int instances = InstanceCount(node);
                float areaPerUnit = OwnPaintAreaPerUnit(node);   // ← вот здесь вызывается OwnPaintAreaPerUnit
                if (areaPerUnit <= 0) continue;

                decimal area = (decimal)(areaPerUnit * instances);
                paintItems.Add((
                    Area: area,
                    ChamberArea: (float)area / 2f,
                    PieceCount: PaintScopePieceCountPerUnit(node) * instances,
                    Assembly: node,
                    IsLoose: false));
            }

            if (!string.IsNullOrEmpty(LooseRal) && LooseSquare > 0)
                paintItems.Add(((decimal)LooseSquare, LooseSquare / 2f, loosePartsList.Sum(x => x.count), null, true));

            if (paintItems.Count > 0)
            {
                var paintGroups = paintItems.GroupBy(item => new
                {
                    Ral = item.IsLoose ? LooseRal : item.Assembly?.Ral,
                    Structure = item.IsLoose ? LooseStructure
                        : (string.IsNullOrEmpty(item.Assembly?.Structure) ? "глян" : item.Assembly.Structure)
                });

                foreach (var group in paintGroups)
                {
                    decimal totalArea = group.Sum(item => item.Area);
                    float totalChamberArea = group.Sum(item => item.ChamberArea);
                    int totalCountPieces = group.Sum(item => item.PieceCount);
                    if (totalArea <= 0) continue;

                    int loadCount = (int)Math.Ceiling(totalChamberArea / ChamberCapacitySqM);
                    if (loadCount < 1) loadCount = 1;

                    decimal costByArea = PricePerSqM * totalArea;
                    decimal costByLoad = loadCount * MinLoadPrice;
                    decimal costByPiece = totalCountPieces * MinPiecePrice;
                    decimal finalGroupPrice = Math.Max(costByArea, Math.Max(costByLoad, costByPiece));

                    decimal minPaintWork = (decimal)(MainWindow.M.Works.FirstOrDefault(w => w.Name == "Окраска")?.Price ?? 0);
                    if (minPaintWork > 0 && finalGroupPrice < minPaintWork) finalGroupPrice = minPaintWork;

                    string paintDesc = $"О ({group.Key.Ral} {group.Key.Structure})";

                    foreach (var item in group)
                    {
                        decimal ratio = totalArea > 0 ? item.Area / totalArea : 0;
                        decimal assignedPrice = finalGroupPrice * ratio;

                        if (item.IsLoose)
                        {
                            LoosePaintPrice += (float)assignedPrice;
                            if (string.IsNullOrEmpty(LooseDescription) || !LooseDescription.Contains("О ("))
                                LooseDescription = string.IsNullOrEmpty(LooseDescription) ? paintDesc : $"{LooseDescription} + {paintDesc}";
                        }
                        else if (item.Assembly != null)
                        {
                            item.Assembly.PaintPrice += (float)assignedPrice;
                            if (string.IsNullOrEmpty(item.Assembly.Description) || !item.Assembly.Description.Contains("О ("))
                                item.Assembly.Description = string.IsNullOrEmpty(item.Assembly.Description) ? paintDesc : $"{item.Assembly.Description} + {paintDesc}";
                        }
                    }
                }
            }
        }

        private void ApplyGlobalToAllAssemblies(object sender, RoutedEventArgs e)
        {
            var nodes = AllNodes.ToList();
            if (nodes.Count == 0)
            {
                MessageBox.Show("Нет сборок для применения параметров!", "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? globalWeld = LooseWeld?.Trim();
            string? globalType = LooseWeldType;
            string? globalRal = LooseRal?.Trim();
            string? globalStructure = LooseStructure;

            _suppressWorksRecalc = true;
            try
            {
                foreach (var node in nodes)
                {
                    if (!string.IsNullOrEmpty(globalWeld)) node.Weld = globalWeld;
                    if (!string.IsNullOrEmpty(globalType)) node.Type = globalType;
                    if (!string.IsNullOrEmpty(globalRal)) node.Ral = globalRal;
                    if (!string.IsNullOrEmpty(globalStructure)) node.Structure = globalStructure;
                }
            }
            finally { _suppressWorksRecalc = false; }

            Set_WorksPrice();
            MessageBox.Show($"Параметры применены ко всем сборкам, включая подсборки ({nodes.Count} шт).",
                "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // Возвращает (масса, геом.площадь, расчётная площадь) на ОДНУ сборку узла.
        // Post-order: дети посчитаны раньше родителя.
        private (float Mass, float Geo, float Cost) RollupTotals(Assembly a)
        {
            float mass = 0, geo = 0, cost = 0;
            foreach (var p in a.Particles)
            {
                Part? part = MainWindow.M.Parts.FirstOrDefault(x => x.Title == p.Title);
                if (part == null) continue;
                mass += part.Mass * p.Count;
                geo += GetGeometricSquare(part) * p.Count;
                cost += CalculatePartSquare(part, isDoubleSided: true) * p.Count;
            }
            foreach (var sub in a.SubAssemblies)
            {
                var t = RollupTotals(sub);
                mass += t.Mass * sub.Count;
                geo += t.Geo * sub.Count;
                cost += t.Cost * sub.Count;
            }
            a.Mass = mass;
            a.Square = geo;
            a.TotalMass = mass * a.Count;
            a.TotalSquare = geo * a.Count;
            a.TotalCostSquare = cost * a.Count;
            return (mass, geo, cost);
        }

        // Площадь покраски СОБСТВЕННОГО скоупа узла (на одну штуку):
        // свои детали + подсборки без своего цвета. Покрашенные подсборки — отдельный скоуп.
        private float OwnPaintAreaPerUnit(Assembly a)
        {
            float area = 0;
            foreach (var p in a.Particles)
            {
                var part = MainWindow.M.Parts.FirstOrDefault(x => x.Title == p.Title);
                if (part != null) area += CalculatePartSquare(part, true) * p.Count;
            }
            foreach (var sub in a.SubAssemblies)
                if (string.IsNullOrEmpty(sub.Ral))
                    area += OwnPaintAreaPerUnit(sub) * sub.Count;
            return area;
        }

        // Рассчитывает чистую геометрическую площадь детали в кв.м. (без коэффициентов стоимости).
        public static float GetGeometricSquare(Part part)
        {
            if (!part.PropsDict.ContainsKey(100) || part.PropsDict[100].Count < 2)
                return 0;
            float width = MainWindow.Parser(part.PropsDict[100][0]);
            float height = MainWindow.Parser(part.PropsDict[100][1]);
            if (height == 0) { height = 1; width *= 1000000; }
            float baseAreaMm2 = width * height;
            bool isPipe = part.Description == "Т";
            float divisor = isPipe ? 1_000_000f : 500_000f;
            return baseAreaMm2 / divisor;
        }

        // Рассчитывает площадь одной детали в кв.м. с коэффициентами стоимости.
        public static float CalculatePartSquare(Part part, bool isDoubleSided = true)
        {
            if (!part.PropsDict.ContainsKey(100) || part.PropsDict[100].Count < 2)
                return 0;
            var width = MainWindow.Parser(part.PropsDict[100][0]);
            var height = MainWindow.Parser(part.PropsDict[100][1]);
            if (height == 0) { height = 1; width *= 1000000; }

            float massFactor = part.Mass switch { <= 50 => 1, <= 100 => 1.5f, <= 150 => 2, _ => 3 };
            float destinyFactor = part.Destiny switch { >= 10 => 1.5f, >= 8 => 1.4f, >= 5 => 1.3f, _ => 1 };
            float baseAreaMm2 = massFactor * destinyFactor * width * height;
            float divisor = isDoubleSided ? 500_000f : 1_000_000f;
            return baseAreaMm2 / divisor;
        }

        // Переводит математическое выражение в число мм сварки
        private static float ParserWeld(string _weld)
        {
            try
            {
                object result = new DataTable().Compute(_weld, null);
                if (float.TryParse($"{result}", out float f)) return f / 10;
            }
            catch
            {
                MainWindow.M.StatusBegin("В поле длины свариваемой поверхности должно быть число или математическое выражение");
            }
            return 0;
        }


        //----------Перетаскивание деталей и сборок----------//

        private Point _dragStartPoint;
        private Assembly? _draggedAssembly;
        private TreeViewItem? _dragOverItem;

        // ---------- Перетаскивание подсборок за ручку ----------
        private void DragHandle_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not FrameworkElement fe || fe.DataContext is not Assembly a) return;
            // Корневые сборки перетаскивать запрещено
            if (Assemblies.Contains(a)) { _draggedAssembly = null; return; }
            _dragStartPoint = e.GetPosition(null);
            _draggedAssembly = a;
            e.Handled = true;
        }

        private void DragHandle_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _draggedAssembly == null) return;
            var diff = e.GetPosition(null) - _dragStartPoint;
            if (Math.Abs(diff.X) < 6 && Math.Abs(diff.Y) < 6) return;

            var moved = _draggedAssembly;
            _draggedAssembly = null;
            if (Assemblies.Contains(moved)) return;   // двойная защита корня
            DragDrop.DoDragDrop((FrameworkElement)sender, new DataObject("ASSEMBLY", moved), DragDropEffects.Move);
        }

        /// Раскрывает путь от корня до узла (работает на любой глубине).
        private async void ExpandAssemblyItem(Assembly assembly)
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            var path = new Stack<Assembly>();
            for (var n = assembly; n != null; n = n.Parent) path.Push(n);

            ItemsControl current = ParticleStack;
            while (path.Count > 0)
            {
                var node = path.Pop();
                if (current.ItemContainerGenerator.ContainerFromItem(node) is TreeViewItem tvi)
                {
                    if (!tvi.IsExpanded) { tvi.IsExpanded = true; tvi.UpdateLayout(); }
                    current = tvi;
                }
                else break;
            }
        }

        private void ListView_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(null);

            // не даём ListBox схлопнуть множественное выделение при начале перетаскивания
            if (sender is ListView lv && lv.SelectionMode == SelectionMode.Extended && lv.SelectedItems.Count > 1)
            {
                if (ItemsControl.ContainerFromElement(lv, e.OriginalSource as DependencyObject) is ListViewItem item && item.IsSelected)
                    e.Handled = true;
            }
        }

        private void ListView_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || sender is not ListView lv) return;
            var diff = e.GetPosition(null) - _dragStartPoint;
            if (Math.Abs(diff.X) < 10 && Math.Abs(diff.Y) < 10) return;

            if (lv.SelectedItem is NodeTypeItem nodeType)
            {
                DragDrop.DoDragDrop(lv, new DataObject("NODETYPE", nodeType.TypeId), DragDropEffects.Copy);
                return;
            }

            var parts = lv.SelectedItems.OfType<Part>().Where(p => p.Count > 0).ToList();
            if (parts.Count == 0) return;
            _draggedParts = parts;
            DragDrop.DoDragDrop(lv, new DataObject("PARTICLES", parts), DragDropEffects.Move);
        }

        private void TreeView_DragOver(object sender, DragEventArgs e)
        {
            var hitItem = GetTreeViewItemFromPoint(e.GetPosition(ParticleStack));
            var target = ResolveTargetAssembly(hitItem);

            if (_dragOverItem != null && _dragOverItem != hitItem)
            {
                _dragOverItem.ClearValue(BackgroundProperty);
                _dragOverItem = null;
            }

            bool canDrop = false;
            if (e.Data.GetDataPresent("PARTICLES") || e.Data.GetDataPresent("NODETYPE"))
                canDrop = target != null;
            else if (e.Data.GetDataPresent("ASSEMBLY") && e.Data.GetData("ASSEMBLY") is Assembly moved)
                canDrop = target != null && !Assemblies.Contains(moved)
                          && moved.CanNestInto(target) && moved.Parent != target;

            if (canDrop && hitItem != null)
            {
                _dragOverItem = hitItem;
                hitItem.Background = new SolidColorBrush(Color.FromArgb(40, 0, 120, 215));
                e.Effects = e.Data.GetDataPresent("NODETYPE") ? DragDropEffects.Copy : DragDropEffects.Move;
            }
            else e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private void TreeView_Drop(object sender, DragEventArgs e)
        {
            var hitItem = GetTreeViewItemFromPoint(e.GetPosition(ParticleStack));
            var target = ResolveTargetAssembly(hitItem);

            if (_dragOverItem != null)
            {
                _dragOverItem.ClearValue(BackgroundProperty);
                _dragOverItem = null;
            }

            // --- Вставка типа из палитры ---
            if (e.Data.GetDataPresent("NODETYPE") && target != null && e.Data.GetData("NODETYPE") is Guid typeId)
            {
                var srcType = AllNodes.FirstOrDefault(n => n.TypeId == typeId);
                if (srcType != null)
                {
                    Assembly clone;
                    _isSyncing = true;
                    try { clone = DeepClone(srcType); }
                    finally { _isSyncing = false; }
                    target.SubAssemblies.Add(clone);
                    SyncType(target);
                    RebuildParentLinks();
                    ExpandAssemblyItem(target);
                    RefreshCurrentPartsUI();
                }
                e.Handled = true;
                return;
            }

            // --- Перенос подсборки ---
            if (e.Data.GetDataPresent("ASSEMBLY"))
            {
                if (target != null && e.Data.GetData("ASSEMBLY") is Assembly moved
                    && !Assemblies.Contains(moved) && moved.CanNestInto(target) && moved.Parent != target)
                {
                    var oldParent = moved.Parent;
                    DetachFromCurrentParent(moved);
                    target.SubAssemblies.Add(moved);
                    SyncType(target);
                    if (oldParent != null) SyncType(oldParent);
                    RebuildParentLinks();
                    ExpandAssemblyItem(target);
                    RefreshCurrentPartsUI();
                }
                e.Handled = true;
                return;
            }

            // --- Перенос выделения деталей (одна или несколько) ---
            if (e.Data.GetDataPresent("PARTICLES") && target != null)
            {
                var payload = (e.Data.GetData("PARTICLES") as IEnumerable<Part>) ?? _draggedParts;
                var parts = payload?.Where(p => p.Count > 0).ToList() ?? new List<Part>();
                if (parts.Count > 0)
                {
                    bool wasEmpty = target.ChildrenCount == 0;
                    int added = AddPartsToNode(target, parts);

                    SyncType(target);
                    if (wasEmpty && target.ChildrenCount > 0) ExpandAssemblyItem(target);

                    var listView = PartsList;
                    double scrollOffset = listView != null ? GetScrollViewer(listView)?.VerticalOffset ?? 0 : 0;

                    RefreshCurrentPartsUI();

                    if (listView != null && scrollOffset > 0)
                        Dispatcher.BeginInvoke(new Action(() =>
                            GetScrollViewer(listView)?.ScrollToVerticalOffset(scrollOffset)), DispatcherPriority.Loaded);

                    if (added > 0)
                        MainWindow.M.StatusBegin($"В узел «{target.Title}» добавлено позиций: {added}",
                            MainWindow.StatusMessageType.Success);
                }
                e.Handled = true;
                return;
            }

            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        // Старт перетаскивания сборки за заголовок (вешается на Border в XAML)
        private void AssemblyHeader_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Не мешаем вводу текста и нажатию кнопок внутри заголовка
            if (e.OriginalSource is TextBoxBase || e.OriginalSource is ButtonBase) return;
            _dragStartPoint = e.GetPosition(null);
            _draggedAssembly = (sender as FrameworkElement)?.DataContext as Assembly;
        }

        private void AssemblyHeader_MouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _draggedAssembly == null) return;
            var diff = e.GetPosition(null) - _dragStartPoint;
            if (Math.Abs(diff.X) > 10 || Math.Abs(diff.Y) > 10)
            {
                var data = new DataObject("ASSEMBLY", _draggedAssembly);
                _draggedAssembly = null;
                DragDrop.DoDragDrop((FrameworkElement)sender, data, DragDropEffects.Move);
            }
        }

        private TreeViewItem? GetTreeViewItemFromPoint(Point point)
        {
            var element = ParticleStack.InputHitTest(point) as DependencyObject;
            while (element != null && element is not TreeViewItem)
                element = VisualTreeHelper.GetParent(element);
            return element as TreeViewItem;
        }

        // Цель броска: сама сборка, либо сборка-владелец детали (если курсор на строке детали)
        private Assembly? ResolveTargetAssembly(TreeViewItem? item)
        {
            if (item?.DataContext is Assembly a) return a;
            if (item?.DataContext is Particle p)
                return AllNodes.FirstOrDefault(n => n.Particles.Contains(p));
            return null;
        }

        private async void HighlightNewItem(Assembly assembly, Particle particle)
        {
            await Dispatcher.Yield(DispatcherPriority.Background);
            var treeViewItem = FindVisualChildByDataContext<TreeViewItem>(ParticleStack, particle);
            if (treeViewItem != null)
            {
                treeViewItem.BringIntoView();
                var originalBg = treeViewItem.Background;
                treeViewItem.Background = Brushes.LightBlue;
                await System.Threading.Tasks.Task.Delay(3000);
                treeViewItem.Background = originalBg;
            }
        }

        public static T? FindVisualChildByDataContext<T>(DependencyObject parent, object dataContext) where T : FrameworkElement
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t && t.DataContext == dataContext)
                    return t;
                var result = FindVisualChildByDataContext<T>(child, dataContext);
                if (result != null)
                    return result;
            }
            return null;
        }

        private ScrollViewer? GetScrollViewer(DependencyObject o)
        {
            if (o is ScrollViewer) return (ScrollViewer)o;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            {
                var child = VisualTreeHelper.GetChild(o, i);
                var result = GetScrollViewer(child);
                if (result != null) return result;
            }
            return null;
        }

        private T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t) return t;
                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }


        // ===== Режим структуры / ведомость / палитра =====
        private bool _isStructureMode;
        public bool IsStructureMode
        {
            get => _isStructureMode;
            set
            {
                if (_isStructureMode != value)
                {
                    _isStructureMode = value;
                    OnPropertyChanged();
                    if (CheckAssembliesBtn != null)
                        CheckAssembliesBtn.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                }
            }
        }

        /// Количество комплектов для штучных деталей (задаётся из режима заявки)
        public int KitCount { get; set; } = 1;

        /// Признак: количества были записаны в заявку (используется RequestControl)
        public bool StructureApplied { get; set; }

        private bool _structureDirty;
        private string _applyStatusText = "";
        public string ApplyStatusText
        {
            get => _applyStatusText;
            set { if (_applyStatusText != value) { _applyStatusText = value; OnPropertyChanged(); } }
        }

        public ObservableCollection<BomRow> BomRows { get; } = new();
        public ObservableCollection<NodeTypeItem> NodeTypes { get; } = new();

        private string _bomSummaryText = "";
        public string BomSummaryText
        {
            get => _bomSummaryText;
            set { if (_bomSummaryText != value) { _bomSummaryText = value; OnPropertyChanged(); } }
        }

        private void StructureMode_Changed(object sender, RoutedEventArgs e) => RefreshCurrentPartsUI();

        private void UpdateApplyState()
        {
            ApplyStatusText = Assemblies.Count == 0 ? "Создайте сборку"
                : _structureDirty ? "⚠ Структура изменена — нажмите «Применить»"
                : "✔ Количество актуально";
        }

        private void RefreshBom()
        {
            var totals = ComputeAssignedCounts();
            var sources = MainWindow.M.Parts.Union(MainWindow.M.BasketControls.Select(b => b.Basket)).ToList();
            int kits = Math.Max(1, KitCount);

            BomRows.Clear();
            foreach (var s in sources.OrderBy(p => p.Title))
            {
                string title = s.Title ?? "";
                int total = totals.TryGetValue(title, out int t) ? t : 0;
                bool loose = total == 0;
                // Штучные детали в режиме структуры умножаются на число комплектов
                int final = loose ? (IsStructureMode ? s.Count * kits : s.Count) : total;
                BomRows.Add(new BomRow
                {
                    Title = title,
                    Metal = s.Metal ?? "",
                    InRequest = s.Count,
                    Total = final,
                    IsLoose = loose,
                    Mass = s.Mass * final
                });
            }
            foreach (var kv in totals.Where(kv => !sources.Any(s => s.Title == kv.Key)))
                BomRows.Add(new BomRow { Title = kv.Key, Total = kv.Value, IsMissing = true });

            BomSummaryText = $"Всего: {BomRows.Sum(r => r.Total)} шт · {BomRows.Sum(r => r.Mass):N0} кг";
        }

        private void ApplyBom(object sender, RoutedEventArgs e)
        {
            string report = CheckAssemblies();
            if (!report.Contains("корректно"))
            {
                MessageBox.Show(report, "Сначала исправьте ошибки", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            RefreshBom();
            var rows = BomRows.ToList();
            if (rows.Any(r => r.IsMissing))
            {
                MessageBox.Show("В дереве есть детали, отсутствующие в заявке:\n" +
                    string.Join("\n", rows.Where(r => r.IsMissing).Select(r => r.Title)),
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var rc = MainWindow.M.RequestControl;
            if (rc != null)
            {
                // ===== РЕЖИМ ЗАЯВКИ: записываем количества в TechItems =====
                int changed = rows.Count(r => !r.IsLoose && r.Total != r.InRequest);
                int loose = rows.Count(r => r.IsLoose);
                var answer = MessageBox.Show(
                    $"Записать количества в заявку?\n\n" +
                    $"• По структуре: {rows.Count(r => !r.IsLoose)} позиций (из них изменится: {changed})\n" +
                    $"• Штучных (вне сборок): {loose} поз. × {Math.Max(1, KitCount)} компл.\n\n" +
                    $"Всего деталей: {rows.Sum(r => r.Total)} шт.",
                    "Применить количество", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;

                rc.ApplyBomToRequest(rows.ToDictionary(r => r.Title, r => r.Total));
                _structureDirty = false;
                StructureApplied = true;
                UpdateApplyState();
                MainWindow.M.StatusBegin("Количество деталей рассчитано по структуре и записано в заявку",
                    MainWindow.StatusMessageType.Success);
                return;
            }

            // ===== ОБЫЧНЫЙ РЕЖИМ: записываем количества в нарезанные детали =====
            if (IsStructureMode && MainWindow.M.Count > 1)
            {
                MessageBox.Show("Глобальное «Количество» в главном окне будет сброшено до 1,\n" +
                    "так как число изделий уже учтено в корневых сборках.",
                    "Внимание", MessageBoxButton.OK, MessageBoxImage.Information);
                MainWindow.M.SetCount(1);
            }
            var preview = string.Join("\n", rows.Where(r => !r.IsLoose && r.Delta != 0).Take(20)
                .Select(r => $"{r.Title}: {r.InRequest} → {r.Total}"));
            if (MessageBox.Show($"Перенести количества в расчёт?\n\n{preview}\n\nРаскладки потребуется перестроить.",
                "Применить количество", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            foreach (var row in rows.Where(r => !r.IsLoose))
            {
                var src = MainWindow.M.Parts.FirstOrDefault(p => p.Title == row.Title)
                       ?? MainWindow.M.BasketControls.Select(b => b.Basket).FirstOrDefault(p => p.Title == row.Title);
                if (src == null) continue;
                src.Count = row.Total;
                src.NotifyTotalChanged();
            }
            MainWindow.M.InvalidatePartsData();
            MainWindow.M.UpdateResult();
            _structureDirty = false;
            UpdateApplyState();
            MainWindow.M.StatusBegin("Количество деталей рассчитано по структуре. Перестройте раскладки.",
                MainWindow.StatusMessageType.Success);
        }

        private static string StructureHash(Assembly a)
        {
            var parts = string.Join("|", a.Particles.OrderBy(p => p.Title).Select(p => $"{p.Title}:{p.Count}"));
            var subs = string.Join("|", a.SubAssemblies.OrderBy(s => s.TypeId).Select(s => $"{s.TypeId}:{s.Count}:{StructureHash(s)}"));
            return $"{parts}#{subs}#{a.Weld}#{a.Type}#{a.Ral}#{a.Structure}";
        }

        private void MakeUnique(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not Assembly node) return;
            node.TypeId = Guid.NewGuid();
            RefreshCurrentPartsUI();
        }

        private void SyncSameType(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not Assembly src) return;
            var targets = AllNodes.Where(n => n.TypeId == src.TypeId && !ReferenceEquals(n, src)).ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show("Других узлов этого типа нет.", "Информация", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (MessageBox.Show($"Обновить состав ещё {targets.Count} узл(ов) типа \"{src.Title}\" по этому образцу?\n" +
                "Количество каждого узла сохранится.", "Синхронизация типа",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

            foreach (var t in targets) CopyComposition(src, t);
            RefreshCurrentPartsUI();
        }

        // ===== Подсветка узлов одного типа из палитры =====
        private readonly List<TreeViewItem> _typeHighlightedItems = new();

        private static readonly SolidColorBrush TypeHighlightBrush = Frozen(Color.FromArgb(70, 255, 193, 7));

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private void NodeTypes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (NodeTypesList.SelectedItem is NodeTypeItem item) HighlightNodeType(item.TypeId);
            else ClearTypeHighlight();
        }

        private void ClearTypeHighlight()
        {
            foreach (var tvi in _typeHighlightedItems) tvi.ClearValue(BackgroundProperty);
            _typeHighlightedItems.Clear();
        }

        private void HighlightNodeType(Guid typeId)
        {
            ClearTypeHighlight();
            if (typeId == Guid.Empty) return;

            var nodes = AllNodes.Where(n => n.TypeId == typeId).ToList();
            if (nodes.Count == 0) return;

            // раскрываем путь к каждому экземпляру, иначе контейнеры не сгенерированы
            foreach (var n in nodes) ExpandPathTo(n);

            var items = new List<TreeViewItem>();
            CollectTreeViewItems(ParticleStack, dc => dc is Assembly a && a.TypeId == typeId, items);

            foreach (var tvi in items)
            {
                tvi.SetValue(BackgroundProperty, TypeHighlightBrush);
                _typeHighlightedItems.Add(tvi);
            }
            if (items.Count > 0) items[0].BringIntoView();

            MainWindow.M.StatusBegin($"Подсвечено узлов типа «{nodes[0].Title}»: {items.Count}",
                MainWindow.StatusMessageType.Info);
        }

        private static void CollectTreeViewItems(DependencyObject parent, Func<object?, bool> predicate, List<TreeViewItem> result)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is TreeViewItem tvi && predicate(tvi.DataContext)) result.Add(tvi);
                CollectTreeViewItems(child, predicate, result);
            }
        }

        /// Синхронно раскрывает всех предков узла (сам узел не раскрывает).
        private void ExpandPathTo(Assembly node)
        {
            var path = new Stack<Assembly>();
            for (var n = node.Parent; n != null; n = n.Parent) path.Push(n);

            ItemsControl current = ParticleStack;
            while (path.Count > 0)
            {
                var a = path.Pop();
                if (current.ItemContainerGenerator.ContainerFromItem(a) is TreeViewItem tvi)
                {
                    if (!tvi.IsExpanded) { tvi.IsExpanded = true; tvi.UpdateLayout(); }
                    current = tvi;
                }
                else break;
            }
        }

        /// Кнопка ✕ в палитре: удаляет ВСЕ узлы этого типа из дерева.
        private void RemoveNodeType(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            if ((sender as FrameworkElement)?.DataContext is not NodeTypeItem item) return;

            // глубокие узлы удаляем первыми, чтобы не отрывать родителя от потомка
            var nodes = AllNodes.Where(n => n.TypeId == item.TypeId)
                                .OrderByDescending(n => n.Level)
                                .ToList();
            if (nodes.Count == 0)
            {
                MainWindow.M.StatusBegin("В дереве нет узлов этого типа.", MainWindow.StatusMessageType.Warning);
                return;
            }

            string msg = nodes.Count == 1
                ? $"Удалить узел «{item.Title}» вместе с его содержимым?\nДетали вернутся в общий список."
                : $"Удалить ВСЕ узлы типа «{item.Title}» ({nodes.Count} шт.) вместе с их содержимым?\nДетали вернутся в общий список.";
            if (MessageBox.Show(msg, "Удаление узлов типа", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            foreach (var n in nodes) DetachFromCurrentParent(n);

            ClearTypeHighlight();
            NodeTypesList.SelectedItem = null;
            RefreshCurrentPartsUI();

            MainWindow.M.StatusBegin($"Удалено узлов: {nodes.Count}. Детали возвращены в общий список.",
                MainWindow.StatusMessageType.Success);
        }

        // ===== Множественное выделение деталей =====
        private bool _syncingSelection;
        private List<Part> _draggedParts = new();

        private int _selectedItemsCount;
        public int SelectedItemsCount
        {
            get => _selectedItemsCount;
            set { if (_selectedItemsCount != value) { _selectedItemsCount = value; OnPropertyChanged(); } }
        }

        private void PartsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingSelection) return;
            _syncingSelection = true;
            try { if (PartsList.SelectedItems.Count > 0) BasketsList.SelectedItems.Clear(); }
            finally { _syncingSelection = false; }
            UpdateSelectionState();
        }

        private void BasketsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingSelection) return;
            _syncingSelection = true;
            try { if (BasketsList.SelectedItems.Count > 0) PartsList.SelectedItems.Clear(); }
            finally { _syncingSelection = false; }
            UpdateSelectionState();
        }

        private void UpdateSelectionState()
        {
            SelectedItemsCount = GetSelectedParts().Count;
        }

        private List<Part> GetSelectedParts()
        {
            var parts = PartsList?.SelectedItems.OfType<Part>() ?? Enumerable.Empty<Part>();
            var baskets = BasketsList?.SelectedItems.OfType<Part>() ?? Enumerable.Empty<Part>();
            return parts.Concat(baskets)
                        .Where(p => p.Count > 0)
                        .GroupBy(p => p.Title ?? "")
                        .Select(g => g.First())
                        .ToList();
        }

        private void ClearPartsSelection(object sender, RoutedEventArgs e)
        {
            _syncingSelection = true;
            try
            {
                PartsList?.SelectedItems.Clear();
                BasketsList?.SelectedItems.Clear();
            }
            finally { _syncingSelection = false; }
            UpdateSelectionState();
        }

        /// Добавляет позиции в узел. Возвращает число новых позиций.
        private int AddPartsToNode(Assembly node, IEnumerable<Part> parts)
        {
            int added = 0;
            foreach (var part in parts.Where(p => p.Count > 0))
            {
                if (node.Particles.Any(p => p.Title == part.Title)) continue;
                node.Particles.Add(new Particle
                {
                    Title = part.Title,
                    Count = IsStructureMode ? 1 : part.Count,
                    ImageBytes = part.ImageBytes,
                    Mass = part.Mass,
                    Square = GetGeometricSquare(part)
                });
                added++;
            }
            return added;
        }

        /// Кнопка на карточке узла: добавить выделенные детали.
        private void AddSelectedParts(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement fe || fe.DataContext is not Assembly node) return;

            var selected = GetSelectedParts();
            if (selected.Count == 0)
            {
                MainWindow.M.StatusBegin(
                    "Выделите детали в списке слева (Ctrl / Shift / Ctrl+A), затем нажмите кнопку добавления.",
                    MainWindow.StatusMessageType.Warning);
                return;
            }

            bool wasEmpty = node.ChildrenCount == 0;
            int added = AddPartsToNode(node, selected);
            int skipped = selected.Count - added;

            SyncType(node);
            if (wasEmpty && node.ChildrenCount > 0) ExpandAssemblyItem(node);
            RefreshCurrentPartsUI();

            string msg = added > 0
                ? $"В узел «{node.Title}» добавлено позиций: {added}"
                : $"Все выбранные позиции уже есть в узле «{node.Title}»";
            if (skipped > 0 && added > 0) msg += $" (уже было: {skipped})";
            MainWindow.M.StatusBegin(msg, added > 0 ? MainWindow.StatusMessageType.Success : MainWindow.StatusMessageType.Info);
        }

        /// Временное отключение синхронизации типов и пересчёта работ при массовой загрузке.
        public void BeginBulkLoad()
        {
            _isSyncing = true;
            _suppressWorksRecalc = true;
        }

        public void EndBulkLoad()
        {
            _suppressWorksRecalc = false;
            _isSyncing = false;
        }
    }
}