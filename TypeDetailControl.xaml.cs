using Metal_Code.Models;
using Metal_Code.Utils;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Metal_Code
{
    public partial class TypeDetailControl : UserControl, INotifyPropertyChanged
    {
        // Поля и свойства класса
        #region

        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged([CallerMemberName] string prop = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));

        private int count;
        public int Count
        {
            get => count;
            set
            {
                if (value != count)
                {
                    count = value;
                    OnPropertyChanged(nameof(Count));
                    OnPropertyChanged(nameof(Purchase));
                    OnPropertyChanged(nameof(ClientPricePerKg));
                }
            }
        }

        private float a;
        public float A
        {
            get => a;
            set
            {
                if (value != a)
                {
                    a = value;
                    OnPropertyChanged(nameof(A));
                }
            }
        }

        private float b;
        public float B
        {
            get => b;
            set
            {
                if (value != b)
                {
                    b = value;
                    OnPropertyChanged(nameof(B));
                }
            }
        }

        private float s;
        public float S
        {
            get => s;
            set
            {
                if (value != s)
                {
                    s = value;
                    OnPropertyChanged(nameof(S));
                }
            }
        }

        private float l;
        public float L
        {
            get => l;
            set
            {
                if (value != l)
                {
                    l = value;
                    OnPropertyChanged(nameof(L));
                }
            }
        }

        private float mass;
        public float Mass
        {
            get { return (float)Math.Ceiling(mass); }
            set
            {
                mass = value;
                OnPropertyChanged(nameof(Mass));
                OnPropertyChanged(nameof(Purchase));
                OnPropertyChanged(nameof(ClientPricePerKg));
            }
        }

        private bool hasMetal;
        public bool HasMetal
        {
            get => hasMetal;
            set
            {
                if (value != hasMetal)
                {
                    hasMetal = value;
                    OnPropertyChanged(nameof(HasMetal));
                    OnPropertyChanged(nameof(Purchase));
                    PriceChanged();
                }
            }
        }

        private float price;
        public float Price
        {
            get { return price; }
            set
            {
                price = value;
                OnPropertyChanged(nameof(Price));
            }
        }

        private float result;
        public float Result
        {
            get { return result; }
            set
            {
                result = value;
                OnPropertyChanged(nameof(Result));
                OnPropertyChanged(nameof(ClientPricePerKg));
            }
        }

        private float extraresult;
        public float ExtraResult
        {
            get { return extraresult; }
            set
            {
                if (value != extraresult)
                {
                    extraresult = value;
                    OnPropertyChanged(nameof(ExtraResult));
                    OnPropertyChanged(nameof(HasExtraResult));
                }
            }
        }

        /// <summary>Показывает, задан ли итог материала вручную</summary>
        public bool HasExtraResult => extraresult > 0;

        [OptionalField]
        private float square;
        public float Square
        {
            get => square;
            set
            {
                if (value != square)
                {
                    square = value;
                    OnPropertyChanged(nameof(Square));
                }
            }
        }

        private string? comment;
        public string? Comment
        {
            get => comment;
            set
            {
                if (value != comment)
                {
                    comment = value;
                    OnPropertyChanged(nameof(Comment));
                }
            }
        }

        public readonly DetailControl det;
        public List<WorkControl> WorkControls = new();

        #endregion

        public TypeDetailControl(DetailControl d)
        {
            InitializeComponent();
            det = d;
            DataContext = this;
            TypeDetailDrop.ItemsSource = MainWindow.M.TypeDetails.OrderBy(x => x.Id);
            MetalDrop.ItemsSource = MainWindow.M.Metals.OrderBy(x => x.Id);
            HasMetal = true;
            CreateSort();
        }

        // Основные методы класса
        #region

        public void SetDefaultWork()
        {
            if (TypeDetailDrop.SelectedItem is not TypeDetail type) return;
            if (MainWindow.M.IsLoadData || WorkControls.Count == 0) return;

            string defaultWorkName = type.Name == "Лист металла" ? "Лазерная резка" : "Труборез";
            WorkControl firstWork = WorkControls[0];

            if (firstWork.WorkDrop.SelectedItem is Work currentWork && currentWork.Name == defaultWorkName)
            {
                StartToggleHighlight();
                return;
            }

            bool isSlotEmpty = firstWork.WorkDrop.SelectedItem == null || firstWork.WorkDrop.SelectedIndex == -1;
            bool isCurrentCut = firstWork.workType is ICut;

            if (!isSlotEmpty && !isCurrentCut) return;

            int workIndex = -1;
            for (int i = 0; i < firstWork.WorkDrop.Items.Count; i++)
            {
                if (firstWork.WorkDrop.Items[i] is Work w && w.Name == defaultWorkName)
                {
                    workIndex = i;
                    break;
                }
            }

            if (workIndex < 0) return;

            _isAutoSelecting = true;
            firstWork.WorkDrop.SelectionChanged -= firstWork.CreateWork;
            firstWork.WorkDrop.SelectedIndex = workIndex;
            firstWork.WorkDrop.SelectionChanged += firstWork.CreateWork;
            _isAutoSelecting = false;

            firstWork.CreateWork();
            StartToggleHighlight();
        }

        public void AddWork()
        {
            WorkControl work = new(this);
            WorkControls.Add(work);
            WorksStack.Children.Insert(WorksStack.Children.Count - 1, work);
        }

        private void Remove(object sender, RoutedEventArgs e)
        {
            if (det.TypeDetailControls.Count == 1)
            {
                MessageBox.Show("Нельзя удалить единственную заготовку в детали.\n" +
                    "Вместо этого удалите саму деталь или сначала добавьте новую заготовку.");
                return;
            }
            Remove();
        }

        public void Remove()
        {
            StopToggleHighlight();  // ← Останавливаем анимацию перед удалением
            det.TypeDetailControls.Remove(this);
            det.BilletsStack.Children.Remove(this);
            det.CheckEmptyBillets();
        }

        public delegate void Changed();
        public event Changed? Priced;

        private void SetCount(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox tBox && int.TryParse(tBox.Text, out int count) && count != Count) SetCount(count);
        }

        public void SetCount(int _count)
        {
            Count = _count;
            PriceChanged();
        }

        public void SetExtraResult(float extra)
        {
            ExtraResult = extra;
            ExitResultEdit();
            if (extra > 0 && Mass > 0 && Markup > 0)
            {
                _priceManual = true;
                PurchasePrice = extra / ((double)Mass * Markup);
            }
            PriceChanged();
        }

        private bool _isAutoSelecting = false;

        public Dictionary<string, (string, string, string)> Kinds = new();

        private void CreateSort(object sender, SelectionChangedEventArgs e)
        {
            if (_isAutoSelecting) return;

            if (det.Detail.Title == "Комплект деталей"
                && TypeDetailDrop.SelectedItem is TypeDetail _sheet
                && _sheet.Name != "Лист металла")
            {
                _isAutoSelecting = true;
                foreach (TypeDetail t in MainWindow.M.TypeDetails)
                {
                    if (t.Name == "Лист металла")
                    {
                        TypeDetailDrop.SelectedItem = t;
                        break;
                    }
                }
                _isAutoSelecting = false;

                MainWindow.M.StatusBegin(
                    "В \"Комплекте деталей\" могут быть только \"Листы металла\".\n" +
                    "Чтобы добавить другую заготовку, сначала добавьте новую деталь!");

                CreateSort();
                return;
            }

            if (det.Detail.Title == "Комплект труб"
                && TypeDetailDrop.SelectedItem is TypeDetail _pipe
                && _pipe.Name == "Лист металла")
            {
                _isAutoSelecting = true;
                foreach (TypeDetail t in MainWindow.M.TypeDetails)
                {
                    if (t.Name == "Труба профильная")
                    {
                        TypeDetailDrop.SelectedItem = t;
                        break;
                    }
                }
                _isAutoSelecting = false;

                MainWindow.M.StatusBegin(
                    "В \"Комплекте труб\" не может быть \"Лист металла\".\n" +
                    "Чтобы добавить лист, сначала добавьте новую деталь!");

                CreateSort();
                return;
            }

            CreateSort();
        }

        public void CreateSort(int ndx = 0)
        {
            Kinds.Clear();
            SortDrop.Items.Clear();

            if (TypeDetailDrop.SelectedItem is not TypeDetail type) return;

            if (type.Name == "Лист металла") L = 1;
            else
            {
                A = B = S = 0;
                L = 6000;
            }

            if (det.Detail.IsComplect && type.Name == "Лист металла" && MetalDrop.SelectedItem is Metal metal)
            {
                foreach (WorkControl w in WorkControls)
                {
                    if (w.workType is ICut cut && cut.Items?.Count > 0)
                    {
                        float squareParts = 0;
                        if (cut.Parts?.Count > 0) squareParts = (float)Math.Round(cut.Parts.Sum(p => p.Square * p.Part.Count) / 2, 2);

                        float squareItems = 0;
                        var _items = cut.Items?.GroupBy(c => c.sheetSize);
                        if (_items is not null)
                            foreach (var item in _items)
                            {
                                if (cut is CutControl && item.Key is not null && item.Key.ToLower().Contains('x'))
                                {
                                    string[] props = item.Key.ToLower().Split('x');

                                    if (props.Length > 1)
                                    {
                                        Kinds[$"{item.Key} - {item.Sum(s => s.sheets)} шт"] = (props[0], props[1], $"{S}");

                                        float a = MainWindow.Parser(props[0]);
                                        float b = MainWindow.Parser(props[1]);

                                        squareItems += (float)Math.Round(a * b * item.Sum(s => s.sheets) / 1000000, 2);

                                        if ((metal.Name == "хк" || metal.Name == "ст3" || metal.Name == "09г2с" || metal.Name == "цинк")
                                            && S < 3 && (a > 2500 || b > 1250))
                                        {
                                            if (MainWindow.M.Log is null || !MainWindow.M.Log.Contains($"Проверьте раскрой листов!\nДля материала {metal.Name} толщиной до 3 мм используется лист 2500х1250."))
                                                MainWindow.M.Log += $"\nПроверьте раскрой листов!\nДля материала {metal.Name} толщиной до 3 мм используется раскрой 2500х1250.\n";
                                        }
                                        else if ((metal.Name == "латунь" || metal.Name == "медь") && (a > 1500 || b > 600))
                                        {
                                            if (MainWindow.M.Log is null || !MainWindow.M.Log.Contains($"Проверьте раскрой листов!\nДля материала {metal.Name} используется лист 1500х600."))
                                                MainWindow.M.Log += $"\nПроверьте раскрой листов!\nДля материала {metal.Name} используется раскрой 1500х600.\n";
                                        }
                                    }
                                }
                            }

                        if (squareParts > 0 && squareItems > 0)
                        {
                            float delta = (float)Math.Round(squareParts * 100 / squareItems, 1);
                            if (delta < 60)
                                MainWindow.M.Log += $"\nАнализ заготовки {type.Name} s{S} {metal.Name}:\n" +
                                    $"Общая площадь деталей - {squareParts} м2.\n" +
                                    $"Общая площадь листов - {squareItems} м2.\n" +
                                    $"Плотность раскладки - {delta}%.\n";
                        }
                    }
                    break;
                }
                foreach (string s in Kinds.Keys) SortDrop.Items.Add(s);
                SortDrop.SelectedIndex = 0;
            }
            else if (type.Sort is not null && type.Sort != "")
            {
                string[] strings = type.Sort.Split(',');
                for (int i = 0; i < strings.Length; i += 4) Kinds[strings[i]] = (strings[i + 1], strings[i + 2], strings[i + 3]);

                foreach (string s in Kinds.Keys) SortDrop.Items.Add(s);

                if (type.Name != "Лист металла") A_prop.IsReadOnly = B_prop.IsReadOnly = true;
                SortDrop.SelectedIndex = ndx;
            }
            else A_prop.IsReadOnly = B_prop.IsReadOnly = false;
        }

        private void ChangeSort(object sender, SelectionChangedEventArgs e)
        {
            ResetPriceOnUserEdit();
            ChangeSort();
        }

        public void ChangeSort()
        {
            if (Kinds.Count > 0 && SortDrop.SelectedIndex != -1)
            {
                A = MainWindow.Parser(Kinds[$"{SortDrop.SelectedItem}"].Item1);
                B = MainWindow.Parser(Kinds[$"{SortDrop.SelectedItem}"].Item2);
                S = MainWindow.Parser(Kinds[$"{SortDrop.SelectedItem}"].Item3);

                SortDrop.BorderBrush = new SolidColorBrush(Colors.Gray);
                SortDrop.BorderThickness = new Thickness(1);
            }
            MassCalculate();
        }

        private void SetProperty(object sender, TextChangedEventArgs e)
        {
            if (sender is not TextBox tBox) return;
            tBox.BorderThickness = new Thickness(1);

            bool changed = false;
            switch (tBox.Name)
            {
                case "A_prop": if (float.TryParse(tBox.Text, out float a) && a != A) { A = a; changed = true; } break;
                case "B_prop": if (float.TryParse(tBox.Text, out float b) && b != B) { B = b; changed = true; } break;
                case "S_prop": if (float.TryParse(tBox.Text, out float s) && s != S) { S = s; changed = true; } break;
                case "L_prop": if (float.TryParse(tBox.Text, out float l) && l != L) { L = l; changed = true; } break;
            }

            if (!changed) return;              // привязка отдала то же значение — это не правка пользователя
            ResetPriceOnUserEdit();
            MassCalculate();
        }

        public List<(float, float)> Corners = new()
        {
            (3.5f, 1.2f), (3.5f, 1.2f), (4, 1.3f), (4, 1.3f), (5, 1.7f), (5.5f, 1.8f), (6, 2), (7, 2.3f),
            (7.5f, 2.5f), (7.5f, 2.5f), (8, 2.7f), (8, 2.7f), (9, 3), (9, 3), (10, 3.3f), (12, 4), (12, 4),
            (14, 4.6f), (14, 4.6f), (16, 5.3f), (18f, 6f), (18f, 6f)
        };

        public List<float> Channels = new()
        {
            4.84f, 5.9f, 7.05f, 8.59f, 10.4f, 12.3f, 14.2f, 15.3f, 16.3f, 17.4f, 18.4f, 21, 24, 27.7f, 31.8f, 36.5f, 41.9f, 48.3f
        };

        public List<float> ChannelsSquare = new()
        {
            47.1f, 46.4f, 45.4f, 44.7f, 43.1f, 41.6f, 40.5f, 38.7f, 39.3f, 37.7f, 38.3f, 36.6f, 35, 33.2f, 31, 29.6f, 27.7f, 26.1f
        };

        public Dictionary<string, List<(float, float)>> BeamDict = new()
        {
            ["Двутавр"] = new() { (9.46f, 44.4f), (11.5f, 43.1f), (13.7f, 41.8f), (15.9f, 40.5f), (18.4f, 39.1f), (21, 38.1f), (24, 36.7f), (27.3f, 34.4f), (31.5f, 33), (36.5f, 31.2f) },
            ["Двутавр парал"] = new() { (8.1f, 49.4f), (8.7f, 54.3f), (10.4f, 45.7f), (10.5f, 52.1f), (12.9f, 42.7f), (12.7f, 48.7f), (15.8f, 39.4f), (15.4f, 45.1f), (18, 37.1f), (22.4f, 31.3f) },
            ["Двутавр широк"] = new() { (30.6f, 33.8f), (36.2f, 30.9f), (42.7f, 28.6f), (49.2f, 25.9f), (53.6f, 26), (61, 23.4f), (68.3f, 21.1f), (75.1f, 22.7f), (82.2f, 20.8f), (91.3f, 19.1f) },
            ["Двутавр колон"] = new() { (41.5f, 29.6f), (46.9f, 26.1f), (52.2f, 27.5f), (59.5f, 25.7f), (65.2f, 26.1f), (73.2f, 23.3f), (83.1f, 20.9f), (84.8f, 21.4f), (93.6f, 19.9f), (108.9f, 18.3f) }
        };

        private void MassCalculate(object sender, SelectionChangedEventArgs e)
        {
            ResetPriceOnUserEdit();
            ExtraResult = 0;
            ExitResultEdit();
            MetalDrop.BorderThickness = new Thickness(1);
            MassCalculate();
        }

        public void MassCalculate()
        {
            if (TypeDetailDrop.SelectedItem is not TypeDetail type || MetalDrop.SelectedItem is not Metal metal) return;

            float destiny = MainWindow.M.CorrectDestiny(S);

            float typeRatio = type.Name == "Лист металла" ? 1f
                            : (type.Name?.Contains("Труба") == true ? 1.1f : 1.3f);

            if (metal.Name is not null && type.Name is not null
                && MainWindow.M.MetalDict[metal.Name].ContainsKey(destiny))
                SetBaseline(metal.MassPrice, typeRatio);
            else if (S == 0)
                SetBaseline(metal.MassPrice, 1.3f);

            if (det.Detail.IsComplect)
            {
                foreach (WorkControl w in WorkControls)
                    if (w.workType is ICut cut)
                    {
                        Mass = cut.Mass;

                        Square = 0;
                        if (cut.PartsControl != null && cut.PartsControl.Parts.Count > 0)
                            foreach (PartControl p in cut.PartsControl.Parts)
                                Square += p.Square * p.Part.Count;

                        if (cut.PartDetails?.Count > 0)
                        {
                            foreach (Part part in cut.PartDetails)
                            {
                                if (part.Metal != metal.Name)
                                {
                                    part.Metal = metal.Name;
                                    part.OnPropertyChanged(nameof(Part.Metal));
                                }
                                if (part.Destiny != S)
                                {
                                    part.Destiny = S;
                                    part.OnPropertyChanged(nameof(Part.Destiny));
                                }
                            }

                            PartsToggle.Content = $"{(cut is PipeControl or SawControl ? "(ТР) " : "")}s{S} {metal.Name} ({cut.PartDetails.Sum(x => x.Count)} деталей)";
                        }
                        break;
                    }
            }
            else
            {
                switch (type.Name)
                {
                    case "Труба профильная":
                        Mass = 0.0157f * S * (A + B - 2.86f * S) * L * metal.Density / 7850;
                        Square = L * (A + B) * 2 / 1000000;
                        break;
                    case "Труба круглая":
                    case "Труба круглая ВГП":
                        Mass = (float)Math.PI * S * (A - S) * L * metal.Density / 1000000;
                        Square = L * A * (float)Math.PI / 1000000;
                        break;
                    case "Уголок неравнополочный":
                        if (Kinds.Count > 0 && SortDrop.SelectedIndex != -1)
                        {
                            Mass = (S * (A + B - S) + 0.2146f * (Corners[SortDrop.SelectedIndex].Item1 * Corners[SortDrop.SelectedIndex].Item1
                                - 2 * Corners[SortDrop.SelectedIndex].Item2 * Corners[SortDrop.SelectedIndex].Item2)) * L * metal.Density / 1000000;
                            Square = L * S * (A + B - S) / 1000000;
                        }
                        break;
                    case "Уголок равнополочный":
                        if (Kinds.Count > 0 && SortDrop.SelectedIndex != -1)
                        {
                            Mass = (S * (A + A - S) + 0.2146f * (Corners[SortDrop.SelectedIndex].Item1 * Corners[SortDrop.SelectedIndex].Item1
                                - 2 * Corners[SortDrop.SelectedIndex].Item2 * Corners[SortDrop.SelectedIndex].Item2)) * L * metal.Density / 1000000;
                            Square = L * S * (A + A - S) / 1000000;
                        }
                        break;
                    case "Круг":
                        Mass = (float)Math.PI * A * A * L / 4 * metal.Density / 1000000;
                        Square = 2 * (float)Math.PI * A * L / 1000000;
                        break;
                    case "Квадрат":
                        Mass = A * A * L * metal.Density / 1000000;
                        Square = 2 * (A * L + B * L + A * B) / 1000000;
                        break;
                    case "Швеллер П":
                    case "Швеллер У":
                        if (Kinds.Count > 0 && SortDrop.SelectedIndex != -1)
                        {
                            Mass = Channels[SortDrop.SelectedIndex] * L / 1000;
                            Square = ChannelsSquare[SortDrop.SelectedIndex] * L / 1000000;
                        }
                        break;
                    case "Двутавр":
                    case "Двутавр парал":
                    case "Двутавр широк":
                    case "Двутавр колон":
                        if (Kinds.Count > 0 && SortDrop.SelectedIndex != -1)
                        {
                            Mass = BeamDict[type.Name][SortDrop.SelectedIndex].Item1 * L / 1000;
                            Square = BeamDict[type.Name][SortDrop.SelectedIndex].Item2 * Mass / 1000;
                        }
                        break;
                    default:
                        Mass = A * B * S * L * metal.Density / 1000000;
                        Square = L * (A + B) * 2 / 1000;
                        break;
                }
            }
            PriceChanged();
        }

        public void PriceChanged()
        {
            Result = (float)((HasMetal ? (float)Math.Round(
                (det.Detail.IsComplect ? 1 : Count) *
                (ExtraResult > 0 ? ExtraResult : Price * Mass)
                , 2) : 0) * MainWindow.M.MaterialFactor);

            var work = WorkControls.FirstOrDefault(w => w.workType is CutControl);
            if (work != null && work.workType is CutControl cut)
            {
                CheckBorderlineDimensions(cut);
                CheckBendingMachine(cut);
            }

            Priced?.Invoke();
        }

        private void AddWork(object sender, RoutedEventArgs e) => AddWork();

        private void OnPartsToggleClick(object sender, RoutedEventArgs e)
        {
            if (PartsToggle.IsChecked == true)
            {
                if (S <= 0)
                {
                    MainWindow.M.StatusBegin(
                        "⚠ Внимание: толщина заготовки не указана. Масса деталей не рассчитана. Пожалуйста, задайте толщину в настройках выше.",
                        MainWindow.StatusMessageType.Warning);

                    PartsToggle.IsChecked = false;
                    return;
                }

                foreach (WorkControl w in WorkControls)
                {
                    if (w.workType is CutControl cut && cut.PartsControl is null)
                    {
                        var detail = MainWindow.M.DetailControls.FirstOrDefault(d => d.Detail.Title == "Комплект деталей");
                        if (detail != null && detail != det)
                        {
                            MainWindow.M.StatusBegin($"\"Комплект деталей\" уже есть. Добавьте новую заготовку туда!");
                            return;
                        }

                        cut.PartsControl = new(cut, new());
                        cut.AddPartsControl();
                        det.IsComplectChanged("Комплект деталей");
                    }
                    else if (w.workType is PipeControl pipe && pipe.PartsControl is null)
                    {
                        var detail = MainWindow.M.DetailControls.FirstOrDefault(d => d.Detail.Title == "Комплект труб");
                        if (detail != null && detail != det)
                        {
                            MainWindow.M.StatusBegin($"\"Комплект труб\" уже есть. Добавьте новую заготовку туда!");
                            return;
                        }

                        pipe.PartsControl = new(pipe, new());
                        pipe.AddPartsControl();
                        det.IsComplectChanged("Комплект труб");
                    }
                    else if (w.workType is SawControl saw && saw.PartsControl is null)
                    {
                        var detail = MainWindow.M.DetailControls.FirstOrDefault(d => d.Detail.Title == "Комплект труб");
                        if (detail != null && detail != det)
                        {
                            MainWindow.M.StatusBegin($"\"Комплект труб\" уже есть. Добавьте новую заготовку туда!");
                            return;
                        }

                        saw.PartsControl = new(saw, new());
                        saw.AddPartsControl();
                        det.IsComplectChanged("Комплект труб");
                    }
                    break;
                }
                ((Storyboard)FindResource("ExpandParts")).Begin(this);

                // Выключаем подсветку — пользователь уже нашёл кнопку
                StopToggleHighlight();
            }
            else
            {
                ((Storyboard)FindResource("CollapseParts")).Begin(this);
            }
        }

        /// <summary>
        /// Включает пульсирующую подсветку кнопки PartsToggle,
        /// привлекая внимание пользователя к возможности создания Комплекта деталей.
        /// </summary>
        public void StartToggleHighlight()
        {
            if (PartsToggle == null) return;

            // Запускаем только если PartsControl ещё не создан
            foreach (WorkControl w in WorkControls)
            {
                if (w.workType is CutControl cut && cut.PartsControl is null)
                {
                    ((Storyboard)FindResource("HighlightToggle")).Begin(PartsToggle);
                    return;
                }
                if (w.workType is PipeControl pipe && pipe.PartsControl is null)
                {
                    ((Storyboard)FindResource("HighlightToggle")).Begin(PartsToggle);
                    return;
                }
                if (w.workType is SawControl saw && saw.PartsControl is null)
                {
                    ((Storyboard)FindResource("HighlightToggle")).Begin(PartsToggle);
                    return;
                }
            }
        }

        /// <summary>
        /// Выключает подсветку кнопки PartsToggle.
        /// </summary>
        public void StopToggleHighlight()
        {
            if (PartsToggle == null) return;
            ((Storyboard)FindResource("HighlightToggle")).Stop(PartsToggle);
            ((Storyboard)FindResource("StopHighlightToggle")).Begin(PartsToggle);
        }

        #endregion

        // Тэги комментария
        #region
        public ObservableCollection<CommentTag> CommentTags { get; } = TagManager.LoadTags();

        private void TagButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not CommentTag tag) return;

            // 1. Специфичная логика для системных тегов
            if (tag.Name.Equals("азот", StringComparison.OrdinalIgnoreCase)) { HandleNitrogen(btn); return; }
            if (tag.Name.Equals("рифл", StringComparison.OrdinalIgnoreCase)) { HandleGrooved(btn); return; }
            if (tag.Name.Equals("плен", StringComparison.OrdinalIgnoreCase)) { HandleFilm(btn); return; }

            // 2. Стандартная логика для пользовательских тегов
            // Убрана лишняя вложенная проверка if/else, которая была в вашем коде
            if (IsCommentPresent(tag.Text))
                HandleCommentRemoval(tag.Text);
            else
                HandleCommentAddition(tag.Text);

            // Единое место для обновления UI
            UpdateTagButtonsState();

            if (!string.IsNullOrEmpty(Comment) && !CommentExpander.IsExpanded)
                CommentExpander.IsExpanded = true;
        }

        private void HandleNitrogen(Button btn)
        {
            var work = WorkControls.FirstOrDefault(w => w.workType is CutControl);
            // ⭐ Берем текст напрямую из модели, а не хардкодим
            var tag = CommentTags.FirstOrDefault(t => t.Name.Equals("азот", StringComparison.OrdinalIgnoreCase));
            string tagText = tag?.Text ?? "Азот!";

            if (work != null && work.workType is CutControl cut)
            {
                cut.HaveNitro = !cut.HaveNitro;

                if (cut.HaveNitro) work.Ratio *= (tag?.PriceRatio ?? 1.5f);
                else work.Ratio /= (tag?.PriceRatio ?? 1.5f);

                if (cut.HaveNitro) HandleCommentAddition(tagText);
                else HandleCommentRemoval(tagText);

                btn.Background = cut.HaveNitro ? Brushes.PaleGreen : new SolidColorBrush(Color.FromRgb(245, 245, 245));
                UpdateTagButtonsState();
            }
        }

        private void HandleGrooved(Button btn)
        {
            var work = WorkControls.FirstOrDefault(w => w.workType is CutControl);
            // ⭐ Берем текст напрямую из модели
            var tag = CommentTags.FirstOrDefault(t => t.Name.Equals("рифл", StringComparison.OrdinalIgnoreCase));
            string tagText = tag?.Text ?? "Рифленка!";

            if (work != null && work.workType is CutControl cut)
            {
                cut.IsGrooved = !cut.IsGrooved;

                if (cut.IsGrooved) HandleCommentAddition(tagText);
                else HandleCommentRemoval(tagText);

                btn.Background = cut.IsGrooved ? Brushes.PaleGreen : new SolidColorBrush(Color.FromRgb(245, 245, 245));

                PriceChanged();
                UpdateTagButtonsState();
            }
        }

        private void HandleFilm(Button btn)
        {
            var work = WorkControls.FirstOrDefault(w => w.workType is CutControl);
            // ⭐ Берем текст напрямую из модели
            var tag = CommentTags.FirstOrDefault(t => t.Name.Equals("плен", StringComparison.OrdinalIgnoreCase));
            string tagText = tag?.Text ?? "Пленку не снимать!";

            if (work != null && work.workType is CutControl cut)
            {
                cut.HaveFilm = !cut.HaveFilm;

                if (cut.HaveFilm) work.Ratio *= (tag?.PriceRatio ?? 2.0f);
                else work.Ratio /= (tag?.PriceRatio ?? 2.0f);

                if (cut.HaveFilm) HandleCommentAddition(tagText);
                else HandleCommentRemoval(tagText);

                btn.Background = cut.HaveFilm ? Brushes.PaleGreen : new SolidColorBrush(Color.FromRgb(245, 245, 245));
                UpdateTagButtonsState();
            }
        }

        private void OpenTagSettings(object sender, RoutedEventArgs e)
        {
            var settingsWindow = new TagSettingsWindow(CommentTags);
            if (settingsWindow.ShowDialog() == true)
            {
                TagsPanel.Items.Refresh();
                UpdateTagButtonsState();
            }
        }

        /// <summary>
        /// Принципиально новый механизм: добавляет тег, гарантируя корректные пробелы, 
        /// даже если пользователь вручную склеил текст (например, "Азот!Рифленка!").
        /// </summary>
        private void HandleCommentAddition(string tagText)
        {
            if (string.IsNullOrWhiteSpace(tagText)) return;
            string core = tagText.Trim(); // Работаем с "чистым" текстом тега

            if (string.IsNullOrWhiteSpace(Comment))
            {
                Comment = core;
                UpdateCommentUI();
                return;
            }

            // Проверяем, есть ли уже этот тег (игнорируем регистр и отсутствие пробелов)
            if (Regex.IsMatch(Comment, Regex.Escape(core), RegexOptions.IgnoreCase))
            {
                // Если есть, но без пробелов (например, "Азот!Рифленка!"), нормализуем строку
                Comment = NormalizeCommentSpaces(Comment, core);
            }
            else
            {
                // Добавляем с гарантированным пробелом
                Comment = (Comment.Trim() + " " + core).Trim();
            }

            UpdateCommentUI();
        }

        /// <summary>
        /// Принципиально новый механизм: удаляет тег, "вырезая" его вместе с окружающими пробелами.
        /// Работает даже если теги слиплись ("Азот!Рифленка!" -> "Азот!").
        /// </summary>
        private void HandleCommentRemoval(string tagText)
        {
            if (string.IsNullOrWhiteSpace(Comment) || string.IsNullOrWhiteSpace(tagText)) return;
            string core = tagText.Trim();

            // Regex ищет текст тега с любыми пробелами до и после него (или началом/концом строки)
            string pattern = @"(?i)\s*" + Regex.Escape(core) + @"\s*";

            // Заменяем найденное на один пробел, затем обрезаем края
            string result = Regex.Replace(Comment, pattern, " ").Trim();

            // Схлопываем множественные пробелы, которые могли остаться после вырезания
            Comment = Regex.Replace(result, @"\s+", " ").Trim();

            UpdateCommentUI();
        }

        /// <summary>
        /// Проверяет наличие тега, игнорируя отсутствие пробелов между словами.
        /// </summary>
        private bool IsCommentPresent(string tagText)
        {
            if (string.IsNullOrWhiteSpace(Comment) || string.IsNullOrWhiteSpace(tagText)) return false;
            string core = tagText.Trim();
            return Regex.IsMatch(Comment, Regex.Escape(core), RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Нормализует пробелы в комментарии, если теги слиплись.
        /// Превращает "Азот!Рифленка!" в "Азот! Рифленка!".
        /// </summary>
        private string NormalizeCommentSpaces(string comment, string core)
        {
            // Временно обрамляем искомый текст пробелами
            string temp = Regex.Replace(comment, @"(?i)" + Regex.Escape(core), $" {core} ");
            // Схлопываем все множественные пробелы в один
            return Regex.Replace(temp, @"\s+", " ").Trim();
        }

        private void UpdateCommentUI()
        {
            SetComment(Comment); // Это автоматически вызовет UpdateTagButtonsState()
        }

        private void SetComment(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox box) SetComment(box.Text);
        }

        public void SetComment(string? _comment)
        {
            Comment = _comment;
            if (Comment != null && Comment != "" && CommentExpander.IsExpanded == false)
                CommentExpander.IsExpanded = true;

            // ⭐ Обновляем визуальное состояние кнопок тегов
            UpdateTagButtonsState();
        }

        /// <summary>
        /// Синхронизирует цвет ВСЕХ кнопок тегов с актуальным состоянием.
        /// </summary>
        private void UpdateTagButtonsState()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (CommentTags == null || TagsPanel == null) return;

                foreach (CommentTag tag in CommentTags)
                {
                    var container = TagsPanel.ItemContainerGenerator.ContainerFromItem(tag);
                    if (container is ContentPresenter cp)
                    {
                        var button = FindVisualChild<Button>(cp);
                        if (button != null)
                        {
                            bool isActive = IsTagActive(tag);
                            button.Background = isActive
                                ? Brushes.PaleGreen
                                : new SolidColorBrush(Color.FromRgb(245, 245, 245));
                        }
                    }
                }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>
        /// Универсальная проверка активности тега.
        /// </summary>
        public bool IsTagActive(CommentTag tag)
        {
            if (tag == null) return false;

            var cut = WorkControls.FirstOrDefault(w => w.workType is CutControl)?.workType as CutControl;

            if (tag.Name.Equals("азот", StringComparison.OrdinalIgnoreCase))
                return cut?.HaveNitro == true;

            if (tag.Name.Equals("рифл", StringComparison.OrdinalIgnoreCase))
                return cut?.IsGrooved == true;

            if (tag.Name.Equals("плен", StringComparison.OrdinalIgnoreCase))
                return cut?.HaveFilm == true;

            // Для пользовательских тегов проверяем наличие текста
            return IsCommentPresent(tag.Text);
        }

        private T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T found) return found;
                var result = FindVisualChild<T>(child);
                if (result != null) return result;
            }
            return null;
        }

        private void CheckBorderlineDimensions(CutControl cut)
        {
            if (cut?.PartDetails == null || cut.Items == null) return;

            const float minTotalOffset = 16f; // 8 мм с каждой стороны = 16 мм всего
            const string warningTag = "ВНИМАНИЕ: Нестандартный отступ!";

            // Получаем стандартные размеры листа для текущего материала и толщины
            var standardSheets = GetStandardSheetSizes(MetalDrop.Text, S);

            bool hasBorderline = false;

            foreach (var part in cut.PartDetails)
            {
                if (!part.PropsDict.TryGetValue(100, out List<string>? value) || value.Count < 2) continue;
                double partLen = MainWindow.Parser(part.PropsDict[100][0]);
                double partWid = MainWindow.Parser(part.PropsDict[100][1]);

                if (partLen <= 0 || partWid <= 0) continue;

                // --- ОСНОВНАЯ ЛОГИКА: Проверка относительно стандартных листов ---
                if (standardSheets.Count > 0)
                {
                    foreach (var sheet in standardSheets)
                    {
                        float sheetA = sheet.Width;
                        float sheetB = sheet.Height;

                        // Прямая ориентация
                        bool isBorderlineDirect =
                            (sheetA - partLen > 0 && sheetA - partLen < minTotalOffset) ||
                            (sheetB - partWid > 0 && sheetB - partWid < minTotalOffset);

                        // Повёрнутая ориентация (90°)
                        bool isBorderlineRotated =
                            (sheetA - partWid > 0 && sheetA - partWid < minTotalOffset) ||
                            (sheetB - partLen > 0 && sheetB - partLen < minTotalOffset);

                        if (isBorderlineDirect || isBorderlineRotated)
                        {
                            hasBorderline = true;
                            break; // Нашли совпадение со стандартным листом, дальше проверять нет смысла
                        }
                    }
                }
                // --- FALLBACK: Если материал не распознан, проверяем по фактическим размерам из cut.Items ---
                else
                {
                    foreach (var item in cut.Items)
                    {
                        if (string.IsNullOrEmpty(item.sheetSize)) continue;
                        string[] sheetProps = item.sheetSize.ToLower().Split('x');
                        if (sheetProps.Length >= 2 &&
                            float.TryParse(sheetProps[0], out float sheetA) &&
                            float.TryParse(sheetProps[1], out float sheetB))
                        {
                            bool isBorderlineDirect =
                                (sheetA - partLen > 0 && sheetA - partLen < minTotalOffset) ||
                                (sheetB - partWid > 0 && sheetB - partWid < minTotalOffset);

                            bool isBorderlineRotated =
                                (sheetA - partWid > 0 && sheetA - partWid < minTotalOffset) ||
                                (sheetB - partLen > 0 && sheetB - partLen < minTotalOffset);

                            if (isBorderlineDirect || isBorderlineRotated)
                            {
                                hasBorderline = true;
                                break;
                            }
                        }
                    }
                }

                if (hasBorderline) break; // Достаточно одной проблемной детали
            }

            ApplyBorderlineWarning(hasBorderline, warningTag);
        }

        private void ApplyBorderlineWarning(bool hasWarning, string warningTag)
        {
            string currentComment = Comment ?? "";

            // Регулярное выражение ищет предупреждение с любым количеством пробелов вокруг и внутри
            // \s* означает "ноль или более пробельных символов"
            string pattern = @"\s*ВНИМАНИЕ:\s*Нестандартный\s*отступ!";

            if (hasWarning)
            {
                // 1. Сначала "обнуляем" поле: удаляем старое предупреждение, если оно там есть в любом виде
                string cleanedComment = System.Text.RegularExpressions.Regex.Replace(currentComment, pattern, "").Trim();

                // 2. Проверяем, нет ли уже чистого тега (защита от двойного срабатывания)
                if (!cleanedComment.Contains("ВНИМАНИЕ: Нестандартный отступ!"))
                {
                    // 3. Добавляем аккуратно: если комментарий пустой, то просто тег, иначе через один пробел
                    Comment = string.IsNullOrWhiteSpace(cleanedComment)
                        ? warningTag
                        : cleanedComment + " " + warningTag;

                    if (!CommentExpander.IsExpanded)
                        CommentExpander.IsExpanded = true;
                }
            }
            else
            {
                // Если опасности нет, просто вычищаем комментарий от этого тега
                string cleanedComment = System.Text.RegularExpressions.Regex.Replace(currentComment, pattern, "").Trim();

                // Обновляем свойство только если текст реально изменился (избегаем лишних вызовов OnPropertyChanged)
                if (cleanedComment != currentComment)
                {
                    Comment = cleanedComment;
                }
            }

            OnPropertyChanged(nameof(Comment));
            UpdateTagButtonsState();
        }

        /// <summary>
        /// Возвращает список стандартных (номинальных) размеров листов для заданного материала и толщины.
        /// Если материал не распознан, возвращает пустой список (будет использован fallback на фактический размер).
        /// </summary>
        private List<(float Width, float Height)> GetStandardSheetSizes(string materialName, float thickness)
        {
            var sizes = new List<(float, float)>();
            if (string.IsNullOrEmpty(materialName)) return sizes;

            string matLower = materialName.ToLower().Trim();

            // Сталь ("ст3", "09г2с", "хк", "цинк", "рифл"...)
            if (matLower.Contains("ст") || matLower.Contains("хк") || matLower.Contains("09г2с") || matLower.Contains("цинк") || matLower.Contains("рифл"))
            {
                if (thickness < 3)
                    sizes.Add((2500, 1250));
                else
                    sizes.Add((3000, 1500));
            }
            // Нержавейка
            else if (matLower.Contains("aisi"))
            {
                sizes.Add((3000, 1500));
                sizes.Add((2500, 1250));
                sizes.Add((2000, 1000));
            }
            // Алюминий
            else if (matLower.Contains("амг") || matLower.Contains("д16") || matLower.Contains("ад"))
            {
                sizes.Add((3000, 1500));
                sizes.Add((3000, 1200));
            }
            // Медь / Латунь
            else if (matLower.Contains("медь") || matLower.Contains("латунь"))
            {
                sizes.Add((1500, 600));
            }

            return sizes;
        }

        public void CheckBendingMachine(CutControl cut)
        {
            if (cut.Parts == null) return;

            // 1. Ищем все работы "Гибка" в текущей заготовке
            var bendWorks = cut.Parts
                .SelectMany(w => w.UserControls.OfType<BendControl>())
                .ToList();

            if (bendWorks.Count == 0)
            {
                ApplyBendingWarning(false, "");
                return;
            }

            // 2. Находим максимальную длину гиба среди всех выбранных диапазонов в этой заготовке
            float maxShelfMm = 0;
            Regex shelfRegex = new(@"((\d+\.?\d*)|(\.\d+))");

            foreach (var bend in bendWorks)
            {
                if (bend is null || bend.ShelfDrop.SelectedItem == null) continue;

                string selected = $"{bend.ShelfDrop.SelectedItem}";
                var matches = shelfRegex.Matches(selected);

                if (matches.Count > 0)
                {
                    // matches[^1] берет последнее число в строке (верхнюю границу диапазона, например, "2.55" из "1.3-2.55")
                    float maxMeters = MainWindow.Parser(matches[^1].Value);
                    float shelfMm = maxMeters * 1000f; // Переводим метры в миллиметры

                    if (shelfMm > maxShelfMm)
                    {
                        maxShelfMm = shelfMm;
                    }
                }
            }

            // 3. Если длина гиба не определена, убираем предупреждение
            if (maxShelfMm <= 0)
            {
                ApplyBendingWarning(false, "");
                return;
            }

            // 4. Определяем рекомендуемый станок на основе длины гиба
            // Пороги синхронизированы с ключами вашего BendDict (1.3 м и 2.55 м)
            string machine = "малом (до 1,3 м)";
            if (maxShelfMm > 1300) machine = "среднем (до 2,5 м)";
            if (maxShelfMm > 2550) machine = "большом (до 4,2 м)";

            string warningTag = $" Гибка на {machine} станке!";

            // 5. Применяем предупреждение
            ApplyBendingWarning(true, warningTag);
        }

        private void ApplyBendingWarning(bool hasBending, string warningTag)
        {
            string currentComment = Comment ?? "";
            string pattern = @"\s*Гибка на (?:малом|среднем|большом) \(до \d+[.,]\d+ м\) станке!";

            if (hasBending)
            {
                // 1. Удаляем старое предупреждение, если оно есть (например, при смене длины гиба)
                string cleanedComment = Regex.Replace(currentComment, pattern, "").Trim();

                // 2. Добавляем актуальное, если его еще нет в очищенной строке
                if (!cleanedComment.Contains(warningTag.Trim()))
                {
                    Comment = string.IsNullOrWhiteSpace(cleanedComment)
                        ? warningTag.Trim()
                        : cleanedComment + warningTag;

                    // Разворачиваем экспандер, чтобы оператор увидел предупреждение
                    if (!CommentExpander.IsExpanded)
                        CommentExpander.IsExpanded = true;
                }
            }
            else
            {
                // 3. Если гибки нет или она удалена, просто чистим комментарий от этого тега
                string cleanedComment = Regex.Replace(currentComment, pattern, "").Trim();
                if (cleanedComment != currentComment)
                {
                    Comment = cleanedComment;
                }
            }

            OnPropertyChanged(nameof(Comment));
            UpdateTagButtonsState();
        }

        #endregion

        // Закупка и наценка
        #region

        private static readonly string[] BlackSteel = { "ст3", "хк", "09г2с", "цинк" };

        /// <summary>Базовая наценка, уже заложенная в прайс из базы: 1,2 — черная сталь, 1,25 — остальные</summary>
        public static float DefaultMarkup(string? metalName) =>
            metalName is not null && BlackSteel.Any(m => metalName.Contains(m, StringComparison.OrdinalIgnoreCase))
                ? 1.2f : 1.25f;

        /// <summary>Цена зафиксирована пользователем или восстановлена из расчёта — SetBaseline её не перетирает</summary>
        private bool _priceManual;

        private double purchasePrice;   // double — чтобы деление/умножение не «съедало» копейки на тоннаже
        /// <summary>Закупочная цена металла, руб/кг (без наценки и без MaterialFactor)</summary>
        public double PurchasePrice
        {
            get => purchasePrice;
            private set
            {
                if (purchasePrice == value) return;
                purchasePrice = value;
                OnPropertyChanged(nameof(PurchasePrice));
                OnPropertyChanged(nameof(Purchase));
            }
        }

        /// <summary>Итоговая стоимость 1 кг металла для клиента: итог / вес материала</summary>
        public double ClientPricePerKg
        {
            get
            {
                double totalWeight = (double)Mass * Units;
                if (totalWeight <= 0) return 0;
                return Result / totalWeight;
            }
        }

        private float markup = 1.25f;
        /// <summary>Наценка на закупку металла. Сценарии 3 и 4б.</summary>
        public float Markup
        {
            get => markup;
            set
            {
                if (value <= 0) { OnPropertyChanged(nameof(Markup)); return; }   // вернуть прежнее значение в поле
                if (value == markup) return;
                markup = value;
                _priceManual = true;
                OnPropertyChanged(nameof(Markup));
                ResetExtraResult();      // сценарий 4б: ручной итог больше не действует
                UpdatePrice();           // Purchase остаётся как есть → Result пересчитывается
                PriceChanged();
            }
        }

        /// <summary>Бюджет закупки на всю заготовку, руб (без MaterialFactor). Сценарий 2.</summary>
        public float Purchase
        {
            get => HasMetal ? (float)Math.Round(Units * Mass * purchasePrice, 2) : 0;
            set
            {
                if (value < 0 || Mass <= 0) { OnPropertyChanged(nameof(Purchase)); return; }
                _priceManual = true;
                PurchasePrice = value / (double)(Units * Mass);
                ResetExtraResult();
                UpdatePrice();
                PriceChanged();
            }
        }

        private float Units => det?.Detail?.IsComplect == true ? 1 : Math.Max(Count, 1);

        private void UpdatePrice() => Price = (float)(purchasePrice * Markup);

        private void ResetExtraResult()
        {
            ExtraResult = 0;
            ExitResultEdit();
        }

        private void SetBaseline(float massPrice, float typeRatio)
        {
            if (_priceManual) { UpdatePrice(); return; }
            markup = DefaultMarkup((MetalDrop.SelectedItem as Metal)?.Name);
            OnPropertyChanged(nameof(Markup));
            PurchasePrice = (double)massPrice * typeRatio / markup;     //убрать деление на markup, когда будут обновлены цены на металл
            ExtraResult = 0;
            ExitResultEdit();
            UpdatePrice();
        }

        /// <summary>Сброс фиксации только по реальной правке пользователя, не при загрузке</summary>
        private void ResetPriceOnUserEdit()
        {
            if (!MainWindow.M.IsLoadData) _priceManual = false;
        }

        /// <summary>
        /// Восстановление цен из сохранённого расчёта.
        /// Если сохранён ручной итог (extraResult > 0), он — ведущий, а закупка вычисляется из него;
        /// иначе восстанавливаются сохранённые наценка и закупочная цена.
        /// </summary>
        public void RestorePriceState(float markupValue, double purchasePriceValue, float extraResultValue = 0)
        {
            _priceManual = true;
            markup = markupValue > 0 ? markupValue : markup;       // поле, а не свойство — без лишних пересчётов
            OnPropertyChanged(nameof(Markup));

            if (extraResultValue > 0 && Mass > 0 && markup > 0)
            {
                // ручной итог — ведущий, закупка вычисляется из него
                ExtraResult = extraResultValue;
                purchasePrice = extraResultValue / ((double)Mass * markup);
                OnPropertyChanged(nameof(PurchasePrice));
                OnPropertyChanged(nameof(Purchase));
            }
            else
            {
                PurchasePrice = purchasePriceValue;
                ExtraResult = 0;
            }

            UpdatePrice();
            PriceChanged();
        }

        // ===== Итог-тоггл и панель закупки =====

        /// <summary>Двойной клик по итогу — ручной ввод стоимости материала</summary>
        private void ResultTextEnabled(object sender, MouseButtonEventArgs e)
        {
            if (!HasMetal) return;
            SetCount(1);
            ResultValue.Visibility = Visibility.Collapsed;
            ResultText.Visibility = Visibility.Visible;
            ResultText.IsReadOnly = false;
            ResultText.Focus();
            ResultText.SelectAll();
            e.Handled = true;
        }

        private void SetExtraResult(object sender, RoutedEventArgs e) => CommitResultEdit();

        private void ResultText_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) { CommitResultEdit(); ResultToggle.Focus(); e.Handled = true; }
            else if (e.Key == Key.Escape) { ExitResultEdit(); ResultToggle.Focus(); e.Handled = true; }
        }

        private void CommitResultEdit()
        {
            if (ResultText.Visibility != Visibility.Visible) return;
            float extra = MainWindow.Parser(ResultText.Text);   // понимает и пробелы, и запятую
            ExitResultEdit();
            SetExtraResult(extra);
        }

        private void ExitResultEdit()
        {
            ResultText.IsReadOnly = true;
            ResultText.Visibility = Visibility.Collapsed;
            ResultValue.Visibility = Visibility.Visible;
            ResultText.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        }

        private void PricePanel_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            ResultToggle.IsChecked = false;
            ResultToggle.Focus();
            e.Handled = true;
        }

        private void PriceInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter || sender is not TextBox box) return;
            CommitPriceInput(box);
            e.Handled = true;
        }

        private void PurchaseText_LostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is TextBox box) CommitPriceInput(box);
        }

        /// <summary>Закупка вводится суммой счёта, наценка — коэффициентом</summary>
        private void CommitPriceInput(TextBox box)
        {
            if (box == PurchaseText)
            {
                if (HasMetal && Mass > 0)
                {
                    float value = MainWindow.Parser(box.Text);
                    Purchase = value < 0 ? 0 : value;
                }
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();   // вернуть формат CostConverter
            }
            else
            {
                box.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            }
        }

        private void ResetPriceToBaseline(object sender, RoutedEventArgs e)
        {
            _priceManual = false;
            ExtraResult = 0;
            ExitResultEdit();
            MassCalculate();
            PurchaseText.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        }

        public async void LoadPrices(object sender, RoutedEventArgs e)
        {
            try
            {
                var rawItems = await LoadPriceListFromDialogAsync();
                var averages = PriceAggregator.AggregateToAverages(rawItems);
                var priceMetalWindow = new PriceMetalWindow(this);
                priceMetalWindow.LoadData(averages);
                priceMetalWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка импорта", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public async Task<List<PriceListItem>> LoadPriceListFromDialogAsync()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Выберите прайс-лист(ы) металла",
                Filter = "Excel файлы|*.xls;*.xlsx|Все файлы|*.*",
                DefaultExt = ".xlsx",
                Multiselect = true,
                InitialDirectory = MainWindow.M.connections[5]
            };

            bool? result = dialog.ShowDialog();
            if (result == true && dialog.FileNames.Length > 0)
            {
                var allItems = new List<PriceListItem>();
                var errors = new List<string>();

                foreach (var filePath in dialog.FileNames)
                {
                    try
                    {
                        var parser = new PriceListParserService();
                        var items = await parser.ParseAsync(filePath);
                        allItems.AddRange(items);
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{Path.GetFileName(filePath)}: {ex.Message}");
                    }
                }

                if (allItems.Count == 0 && errors.Count > 0)
                {
                    throw new InvalidOperationException(
                        $"Не удалось обработать ни один файл.\nОшибки:\n{string.Join("\n", errors)}");
                }

                return allItems;
            }

            return new List<PriceListItem>();
        }

        #endregion
    }
}