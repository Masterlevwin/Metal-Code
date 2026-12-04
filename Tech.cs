using ExcelDataReader;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using Path = System.IO.Path;

namespace Metal_Code
{
    public class Tech
    {
        public string ExcelFile;                            //путь к файлу
        public int CountTechItems = 0;                      //кол-во строк заявки
        public List<TechItem> TechItems = new();            //список полученных объектов из строк файла
        public List<TechItem> FoundItems = new();           //список найденных строк
        public List<TechItem> MissingDrawings = new();
        public IEnumerable<string> DirMaterials = null!;    //коллекция папок материалов
        public Tech(string path) { ExcelFile = path; }

        public string Run()
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            string notify = $"Не удается прочитать файл заявки";

            try
            {
                //преобразуем открытый Excel-файл в DataTable для парсинга
                using FileStream stream = File.Open(ExcelFile, FileMode.Open, FileAccess.Read);
                using IExcelDataReader reader = ExcelReaderFactory.CreateReader(stream);
                DataSet result = reader.AsDataSet();
                DataTable table = result.Tables[0];

                // ⭐ Реквизиты для шапки списка ПКИ
                if (result.Tables.Count > 1)
                {
                    var kp = result.Tables[1];
                    if (kp.Rows.Count > 0) _order = Cell(kp.Rows[0], 1);
                    if (kp.Rows.Count > 1) _customer = Cell(kp.Rows[1], 1);
                    if (kp.Rows.Count > 2) _manager = Cell(kp.Rows[2], 1);
                }

                int countAssembly = 1;      //количество комплектов

                // ⭐ Если количество уже пересчитано по структуре сборок ("Применить"),
                // повторно на комплекты не умножаем — иначе ПКИ и детали задвоятся
                var asmSheet = result.Tables.Cast<DataTable>().FirstOrDefault(t => t.TableName == "Сборки")
                               ?? (result.Tables.Count > 2 ? result.Tables[2] : null);
                if (asmSheet != null)
                    foreach (DataRow r in asmSheet.Rows)
                        if (Cell(r, 2) == "Количество применено:" && Cell(r, 3) == "да")
                        { countAssembly = 1; break; }

                if ($"{table.Rows[^1].ItemArray[5]}" == "Кол-во комплектов"
                    && $"{table.Rows[^1].ItemArray[6]}" is not null
                    && ((int)MainWindow.Parser($"{table.Rows[^1].ItemArray[6]}") > 0))
                    countAssembly = (int)MainWindow.Parser($"{table.Rows[^1].ItemArray[6]}");

                //перебираем строки таблицы и заполняем список объектами TechItem
                for (int i = 2; i < table.Rows.Count; i++)
                {
                    if ($"{table.Rows[i].ItemArray[1]}" is null || $"{table.Rows[i].ItemArray[1]}" == "") continue;
                    
                    // ⭐ ПКИ не идут в производство, но собираются в отдельный список
                    if (Cell(table.Rows[i], 13) == "да")
                    {
                        PurchasedItems.Add(new TechItem(
                            $"{table.Rows[i].ItemArray[1]}",
                            $"{table.Rows[i].ItemArray[2]}",
                            $"{table.Rows[i].ItemArray[3]}",
                            $"{table.Rows[i].ItemArray[4]}",
                            $"{table.Rows[i].ItemArray[5]}",
                            $"{(int)MainWindow.Parser($"{table.Rows[i].ItemArray[6]}") * countAssembly}",
                            $"{table.Rows[i].ItemArray[7]}",
                            $"{table.Rows[i].ItemArray[8]}",
                            $"{table.Rows[i].ItemArray[9]}",
                            $"{table.Rows[i].ItemArray[10]}",
                            $"{table.Rows[i].ItemArray[11]}",
                            $"{table.Rows[i].ItemArray[12]}"));
                        continue;
                    }

                    TechItem techItem = new(
                        $"{table.Rows[i].ItemArray[1]}",        //номер чертежа
                        $"{table.Rows[i].ItemArray[2]}",        //профиль
                        $"{table.Rows[i].ItemArray[3]}",        //размеры
                        $"{table.Rows[i].ItemArray[4]}",        //материал
                        $"{table.Rows[i].ItemArray[5]}",        //толщина
                        $"{(int)MainWindow.Parser($"{table.Rows[i].ItemArray[6]}") * countAssembly}",  //количество
                        $"{table.Rows[i].ItemArray[7]}",        //маршрут
                        $"{table.Rows[i].ItemArray[8]}",        //давальческий материал      
                        $"{table.Rows[i].ItemArray[9]}",        //оригинальное наименование от заказчика
                        $"{table.Rows[i].ItemArray[10]}",       //путь к файлу модели
                        $"{table.Rows[i].ItemArray[11]}",       //сгенерирован ли номер чертежа
                        $"{table.Rows[i].ItemArray[12]}");      //гравировка
                    TechItems.Add(techItem);
                }
                CountTechItems = TechItems.Count;

                stream.Close();

                //переносим папки работ в архив
                MigrateDirectories();

                //затем переопределяем материалы и толщины для формирования имен деталей
                foreach (TechItem techItem in TechItems)
                {
                    if (techItem.Material.ToLower().Contains("al") || techItem.Material.ToLower().Contains("амг2"))
                    {
                        techItem.Material = "";
                        techItem.Destiny = $"al{techItem.Destiny}";
                    }
                    else if (techItem.Material.ToLower().Contains("амг") || techItem.Material.ToLower().Contains("д16")) techItem.Destiny = $"al{techItem.Destiny}";
                    else if (techItem.Material.ToLower().Contains("br") || techItem.Material.ToLower().Contains("латунь"))
                    {
                        techItem.Material = "";
                        techItem.Destiny = $"br{techItem.Destiny}";
                    }
                    else if (techItem.Material.ToLower().Contains("cu") || techItem.Material.ToLower().Contains("медь"))
                    {
                        techItem.Material = "";
                        techItem.Destiny = $"cu{techItem.Destiny}";
                    }
                    else techItem.Destiny = $"s{techItem.Destiny}";

                    if (techItem.Destiny.ToLower().Contains('x') || techItem.Destiny.ToLower().Contains('х'))
                        techItem.Destiny = techItem.Destiny.TrimStart('s');
                }

                //получаем коллекцию уникальных строк на основе группировки по материалу и толщине
                DirMaterials = TechItems.GroupBy(m => new { m.Material, m.Destiny, m.HasMaterial })
                    .Select(g => $"{g.Key.Destiny} {g.Key.Material} {g.Key.HasMaterial}");

                //получаем коллекцию, разбитую на группы по работам
                var works = TechItems.GroupBy(w => w.Route);

                string[] extensions = { "pdf", "tiff", "tif", "jpeg", "jpg" };

                // Определяем маппинг: ключевое слово → имя папки
                var workMappings = new Dictionary<string, string>
                {
                    { "гиб", "Гибка" },
                    { "вальц", "Вальцовка" },
                    { "фрез", "Фрезеровка" },
                    { "рез", "Резьба" },
                    { "зен", "Зенковка" },
                    { "зак", "Заклепки" },
                    { "свер", "Сверловка" },
                    { "свар", "Сварка" },
                    { "окр", "Окраска" },
                    { "оц", "Оцинковка" },
                    { "лен", "Лентопил" },
                    { "аква", "Аквабластинг" }
                };

                // Базовый путь — вычисляем один раз
                string? baseDir = Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile));
                if (baseDir != null)
                {
                    // Сортируем PDF-файлы по папкам работ
                    foreach (var work in works)
                    {
                        if (string.IsNullOrWhiteSpace(work.Key)) continue;

                        string keyLower = work.Key.ToLower();

                        // Ищем первое совпадение по ключевому слову
                        foreach (var mapping in workMappings)
                        {
                            if (keyLower.Contains(mapping.Key))
                            {
                                string folderName = mapping.Value;
                                string folderPath = Path.Combine(baseDir, folderName);
                                DirectoryInfo dirWork = Directory.CreateDirectory(folderPath);

                                var fileList = work.ToList();
                                foreach (string extension in extensions)
                                    SortExtension(dirWork, extension.ToLower(), fileList);
                            }
                        }
                    }
                }

                // Список деталей, для которых не нашлось ни одного файла-чертежа
                MissingDrawings = TechItems.Where(t => !t.DrawingFound && !string.IsNullOrWhiteSpace(t.Route) && !t.Route.Contains("грав")).ToList();
                WriteMissingDrawingsReport();

                if (MainWindow.M.TechItems.Count > 0) MainWindow.M.TechItems.Clear();
                MainWindow.M.TechItems = TechItems;

                Create_DirectoriesForCut();     //создаем директории для резки
                CopyReferenceModels();          //оздаем папку "Справка" и копируем 3D-модели
                CreatePurchasedList();          //создаем директорию для ПКИ
                ClearDirectories();             //очищаем пустые папки

                //создаем папку "КП" в директории заявки
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile)) + "\\" + "КП");
            }
            catch (Exception ex) { notify = ex.Message; }

            return $"Обработано {TechItems.Count} строк заявки." +
                (PurchasedItems.Count > 0 ? $" ПКИ: {PurchasedItems.Count} поз." : "") +
                (MissingDrawings.Count > 0 ? $" Без чертежей: {MissingDrawings.Count} (см. «Недостающие чертежи.xlsx»)." : "");
        }

        private void SortExtension(DirectoryInfo dirMain, string extension, List<TechItem> techItems)
        {
            FoundItems.Clear();      //очищаем список ненайденных файлов

            //создаем папки для каждого материала в директории работы
            foreach (var item in DirMaterials) Directory.CreateDirectory(dirMain + "\\" + $"{item}");

            //получаем коллекцию файлов в папке с Excel-файлом
            string? path = Path.GetDirectoryName(ExcelFile);
            if (path is null) return;

            IEnumerable<string> files = Directory.EnumerateFiles(path, $"*.{extension}", SearchOption.TopDirectoryOnly);

            //сортируем полученные ранее объекты TechItem по соответствующим папкам
            foreach (TechItem techItem in techItems)
            {
                //для этого перебираем файлы
                foreach (string file in files)
                {
                    //и на основе имени без расширения (заменяем неразрывные пробелы, очищаем и нормализуем, игнорируем регистр)
                    string nameFile = Path.GetFileNameWithoutExtension(file).Replace("\u00A0", " ").Trim().Normalize().ToLower();

                    //находим совпадение TechItem и файла по номеру чертежа (при этом заменяем неразрывные пробелы,
                    //очищаем и нормализуем, игнорируем регистр и добавляем пробел во избежании ошибки похожих названий)
                    string cleanTechName = techItem.NumberName.Replace("\u00A0", " ").Trim().Normalize().ToLower();
                    if ((nameFile + " ").Contains(cleanTechName + " "))
                    {
                        techItem.DrawingFound = true;

                        //находим сборочные чертежи на основе метки "СБ" и копируем их в корень директории работы
                        if (techItem.NumberName.Contains("СБ"))
                        {
                            TechItems.Remove(techItem);
                            File.Copy(file, dirMain + "\\" + $"{techItem.NumberName}.{extension}");
                        }
                        else
                            //копируем исходный файл в нужный каталог с рабочим именем для нашего производства
                            foreach (var item in DirMaterials)
                                if ($"{techItem.Destiny} {techItem.Material} {techItem.HasMaterial}" == item)
                                {
                                    TechItem? isFounded = FoundItems.FirstOrDefault(x => x.PathToScan == file);
                                    if (isFounded is null)
                                    {
                                        string destination = dirMain + "\\" + $"{item}".Trim() + "\\"
                                            + $"{techItem.NumberName} n{techItem.Count}" + $".{extension}";

                                        int count = 0;

                                        while (File.Exists(destination))    //проверяем, существует ли уже такой файл
                                        {
                                            count++;
                                            destination = dirMain + "\\" + $"{item}".Trim() + "\\"
                                                + $"{techItem.NumberName}_{count} n{techItem.Count}" + $".{extension}";
                                        }

                                        File.Copy(file, destination);
                                        techItem.PathToScan = file;
                                        FoundItems.Add(techItem);           //файл найден
                                    }
                                    else MessageBox.Show($"Проверьте файлы с именами {isFounded.NumberName} и {techItem.NumberName}.\n"
                                        + $"Возможна ошибка!", "Предупреждение", MessageBoxButton.OK, MessageBoxImage.Exclamation);
                                    break;
                                }
                        break;
                    }
                }
            }
        }

        private void Create_DirectoriesForCut()     //метод создания директорий для лазера и трубореза
        {
            //создаем папку "Лазер" в директории Excel-файла
            DirectoryInfo dirLaser = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile)) + "\\" + "Лазер");

            //создаем папку "Труборез" в директории Excel-файла
            DirectoryInfo dirPipe = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile)) + "\\" + "Труборез");

            //создаем папки для каждого материала в директории работы
            foreach (var item in DirMaterials)
            {
                Directory.CreateDirectory(dirLaser + "\\" + $"{item}");
                Directory.CreateDirectory(dirPipe + "\\" + $"{item}");
            }

            //сортируем полученные ранее объекты TechItem по соответствующим папкам
            foreach (TechItem techItem in TechItems)
            {
                //копируем исходный файл в нужный каталог с рабочим именем для нашего производства
                foreach (var item in DirMaterials)
                    if ($"{techItem.Destiny} {techItem.Material} {techItem.HasMaterial}" == item)
                    {
                        if (File.Exists(techItem.PathToModel))
                        {
                            string extension = Path.GetExtension(techItem.PathToModel).ToLower();
                            string dirMain = string.Empty;

                            if (extension == ".dxf") dirMain = dirLaser + "\\" + $"{item}".Trim() + "\\";
                            else if (extension == ".igs") dirMain = dirPipe + "\\" + $"{item}".Trim() + "\\";

                            string cleanName = techItem.NumberName.Trim();

                            string destination = $"{techItem.Route}" == "" ?
                                dirMain + $"{cleanName} {techItem.Material} {techItem.Destiny} n{techItem.Count}{extension}"
                                : dirMain + $"{cleanName} {techItem.Material} {techItem.Destiny} n{techItem.Count} ({Regex.Replace(techItem.Route, @"\b\d+", "")}){extension}";

                            //если файла с таким названием еще нет, просто копируем его
                            if (!File.Exists(destination)) File.Copy(techItem.PathToModel, destination);

                            //если файл с таким же названием уже есть, проверяем оба файла на идентичность
                            else if (!AreFilesTheSame(techItem.PathToModel, destination))
                            {
                                int count = 0;

                                while (File.Exists(destination))    //проверяем, существует ли уже такой файл
                                {
                                    count++;
                                    destination = $"{techItem.Route}" == "" ?
                                    dirMain + $"{cleanName}_{count} {techItem.Material} {techItem.Destiny} n{techItem.Count}{extension}"
                                    : dirMain + $"{cleanName}_{count} {techItem.Material} {techItem.Destiny} n{techItem.Count} ({Regex.Replace(techItem.Route, @"\b\d+", "")}){extension}";
                                }

                                File.Copy(techItem.PathToModel, destination);
                            }
                            break;
                        }
                    }
            }
        }

        /// <summary>
        /// Создает папку "Справка" и копирует в нее файлы .m3d и .step из папки "ТЗ"
        /// </summary>
        private void CopyReferenceModels()
        {
            string? baseDir = Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile));
            if (string.IsNullOrEmpty(baseDir)) return;

            // Определяем исходную папку "ТЗ". 
            // Это либо папка, в которой лежит Excel, либо явная папка "ТЗ" в корневой директории заявки.
            string? sourceDir = Path.GetDirectoryName(ExcelFile);
            string explicitTzDir = Path.Combine(baseDir, "ТЗ");

            if (Directory.Exists(explicitTzDir))
            {
                sourceDir = explicitTzDir;
            }
            else if (sourceDir != null && !sourceDir.EndsWith("ТЗ", StringComparison.OrdinalIgnoreCase))
            {
                // Если мы не нашли явную папку "ТЗ" и текущая папка не называется "ТЗ", 
                // предполагаем, что файлы лежат прямо в папке с Excel-файлом. Оставляем sourceDir как есть.
            }

            if (!Directory.Exists(sourceDir)) return;

            string destDir = Path.Combine(baseDir, "Модели для справок");
            Directory.CreateDirectory(destDir);

            string[] extensions = { "*.m3d", "*.step", "*.stp", "*.SLDDRW" };

            foreach (string ext in extensions)
            {
                string[] files = Directory.GetFiles(sourceDir, ext, SearchOption.TopDirectoryOnly);
                foreach (string file in files)
                {
                    string fileName = Path.GetFileName(file);
                    string destFile = Path.Combine(destDir, fileName);

                    if (File.Exists(destFile))
                    {
                        // Если файл уже существует, проверяем его идентичность (используем ваш существующий метод)
                        if (AreFilesTheSame(file, destFile))
                            continue; // Файл уже есть и он идентичен, пропускаем

                        // Если файлы разные, добавляем числовой суффикс, чтобы не потерять ни один из вариантов
                        int count = 1;
                        string nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
                        string extensionOnly = Path.GetExtension(fileName);

                        while (File.Exists(destFile))
                        {
                            destFile = Path.Combine(destDir, $"{nameWithoutExt}_{count}{extensionOnly}");
                            count++;
                        }
                    }

                    try
                    {
                        File.Copy(file, destFile);
                    }
                    catch (IOException)
                    {
                        // Игнорируем ошибки копирования (например, файл занят другим процессом), 
                        // чтобы не прерывать весь процесс обработки заявки. 
                        // При необходимости здесь можно добавить логирование.
                    }
                }
            }
        }

        private void WriteMissingDrawingsReport()
        {
            if (MissingDrawings.Count == 0) return;

            string? baseDir = Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile));
            if (baseDir == null) return;

            try
            {
                // EPPlus 5+ требует явного указания лицензионного контекста.
                // Если он уже выставлен где-то в приложении — повторная установка безвредна.
                OfficeOpenXml.ExcelPackage.LicenseContext = OfficeOpenXml.LicenseContext.NonCommercial;

                using var package = new OfficeOpenXml.ExcelPackage();
                var ws = package.Workbook.Worksheets.Add("Недостающие чертежи");

                ws.Cells[1, 1].Value = "Наименование";
                ws.Cells[1, 2].Value = "Кол-во";

                int row = 2;
                foreach (TechItem item in MissingDrawings)
                {
                    // Имя файла модели без каталога и без расширения.
                    // Fallback на NumberName — на случай, если PathToModel пуст.
                    string rawPath = item.PathToModel ?? "";
                    string name = string.IsNullOrWhiteSpace(rawPath)
                        ? item.NumberName
                        : Path.GetFileNameWithoutExtension(rawPath);

                    ws.Cells[row, 1].Value = name;

                    // Count — строка; если парсится в int, пишем числом, иначе строкой.
                    ws.Cells[row, 2].Value = int.TryParse(item.Count, out int n) ? n : item.Count;

                    row++;
                }

                using (var header = ws.Cells[1, 1, 1, 2])
                {
                    header.Style.Font.Bold = true;
                    header.Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                }

                ws.Column(1).Width = 40;
                ws.Column(2).Width = 10;

                package.SaveAs(new FileInfo(Path.Combine(baseDir, "Недостающие чертежи.xlsx")));
            }
            catch (Exception) { /* файл занят / нет прав — не роняем заявку */ }
        }

        // Метод сравнения по содержимому (побайтово)
        private static bool AreFilesTheSame(string file1, string file2)
        {
            if (!File.Exists(file1) || !File.Exists(file2))
                return false;

            var info1 = new FileInfo(file1);
            var info2 = new FileInfo(file2);

            if (info1.Length != info2.Length)
                return false;

            using var fs1 = File.OpenRead(file1);
            using var fs2 = File.OpenRead(file2);
            int b1, b2;
            do
            {
                b1 = fs1.ReadByte();
                b2 = fs2.ReadByte();
                if (b1 != b2) return false;
            } while (b1 != -1 && b2 != -1);

            return b1 == b2;
        }

        public void MigrateDirectories()            //метод переноса директорий работ в архив
        {
            string? dirMain = Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile));

            if (dirMain != null)
            {
                string archiveFolderName = $"Архив (от {DateTime.Now:dd.MM.yyyy HH-mm})";
                string archiveDirPath = Path.Combine(dirMain, archiveFolderName);

                // Если такая папка уже есть — добавляем номер
                int count = 1;
                while (Directory.Exists(archiveDirPath))
                {
                    archiveDirPath = Path.Combine(dirMain, $"{archiveFolderName} ({count})");
                    count++;
                }

                // Создаем папку "Архив..."
                Directory.CreateDirectory(archiveDirPath);

                foreach (string dirPath in Directory.GetDirectories(dirMain))
                {
                    DirectoryInfo dirInfo = new(dirPath);

                    if (dirPath.ToLower().Contains("архив") || dirPath.ToLower().Contains("тз")) continue;

                    string targetDirPath = Path.Combine(archiveDirPath, dirInfo.Name);

                    // Если такая папка уже есть в архиве — переименовываем
                    int counter = 1;
                    string uniqueTargetDirPath = targetDirPath;
                    while (Directory.Exists(uniqueTargetDirPath))
                    {
                        uniqueTargetDirPath = Path.Combine(archiveDirPath, $"{dirInfo.Name} ({counter})");
                        counter++;
                    }

                    // Перемещаем каталог
                    Directory.Move(dirPath, uniqueTargetDirPath);
                }
            }
        }

        public void ClearDirectories()              //метод очищения пустых директорий
        {
            string? dirMain = Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile));
            if (dirMain == null) return;

            const string suffix = " Добавить чертежи";

            foreach (string dir in Directory.GetDirectories(dirMain))
            {
                string dirName = Path.GetFileName(dir);

                // ТЗ — не трогаем никогда
                if (dirName.Equals("ТЗ", StringComparison.OrdinalIgnoreCase)) continue;

                // Уже помеченные "Добавить чертежи" — не трогаем:
                // пустые папки материалов внутри служат подсказкой, что нужно приложить
                if (dirName.EndsWith(suffix.Trim(), StringComparison.OrdinalIgnoreCase)) continue;

                // 1) удаляем пустые папки материалов внутри
                foreach (string dm in Directory.GetDirectories(dir))
                    if (Directory.GetFileSystemEntries(dm).Length == 0)
                        Directory.Delete(dm);

                // 2) папка не пуста — оставляем как есть
                if (Directory.GetFileSystemEntries(dir).Length != 0) continue;

                // 3) папка пуста
                // 3a) служебная / архивная — удаляем (как раньше)
                bool isService =
                       dirName.Contains("Архив", StringComparison.OrdinalIgnoreCase)
                    || dirName.Contains("Лазер", StringComparison.OrdinalIgnoreCase)
                    || dirName.Contains("Труборез", StringComparison.OrdinalIgnoreCase)
                    || dirName.Contains("Модели для справок", StringComparison.OrdinalIgnoreCase);

                if (isService)
                {
                    Directory.Delete(dir);
                    continue;
                }

                // 3b) рабочая папка — помечаем
                string target = dir + suffix;
                if (Directory.Exists(target)) continue;
                try { Directory.Move(dir, target); }
                catch (IOException) { /* папка занята — пропускаем */ }
            }
        }

        public List<TechItem> PurchasedItems = new();   // покупные изделия (ПКИ) из заявки
        private string _order = "", _customer = "", _manager = "";

        private static string Cell(DataRow row, int index)
            => index < row.ItemArray.Length ? $"{row.ItemArray[index]}".Trim() : "";

        /// <summary>
        /// Создаёт папку "ПКИ" в корне проекта и текстовый список покупных изделий.
        /// Копирует туда же найденные в "ТЗ" спецификации/картинки по совпадению имён.
        /// </summary>
        private void CreatePurchasedList()
        {
            if (PurchasedItems.Count == 0) return;
            string? baseDir = Path.GetDirectoryName(Path.GetDirectoryName(ExcelFile));
            if (string.IsNullOrEmpty(baseDir)) return;

            try
            {
                string dir = Path.Combine(baseDir, "ПКИ");
                Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine("СПИСОК ПОКУПНЫХ ИЗДЕЛИЙ (ПКИ)");
                if (_order.Length > 0) sb.AppendLine($"Заказ: {_order}");
                if (_customer.Length > 0) sb.AppendLine($"Заказчик: {_customer}");
                if (_manager.Length > 0) sb.AppendLine($"Менеджер: {_manager}");
                sb.AppendLine($"Дата формирования: {DateTime.Now:dd.MM.yyyy HH:mm}");
                sb.AppendLine(new string('-', 60));
                sb.AppendLine();

                for (int i = 0; i < PurchasedItems.Count; i++)
                {
                    TechItem item = PurchasedItems[i];
                    string name = item.NumberName;
                    if (!string.IsNullOrWhiteSpace(item.Sizes)) name += $" — {item.Sizes}";
                    else if (!string.IsNullOrWhiteSpace(item.Profile)) name += $" — {item.Profile}";

                    sb.AppendLine($"{i + 1}. {name} — {item.Count} шт");
                    if (!string.IsNullOrWhiteSpace(item.Route))
                        sb.AppendLine($"    Примечание: {item.Route}");
                }

                int totalPieces = PurchasedItems.Sum(p => int.TryParse(p.Count, out int c) ? c : 0);
                sb.AppendLine();
                sb.AppendLine(new string('-', 60));
                sb.AppendLine($"Всего позиций: {PurchasedItems.Count}");
                sb.AppendLine($"Всего штук: {totalPieces}");

                // UTF-8 с BOM — чтобы кириллица корректно открывалась в Блокноте и Excel
                File.WriteAllText(Path.Combine(dir, "Список ПКИ.txt"), sb.ToString(), new UTF8Encoding(true));

                // Копируем спецификации/изображения ПКИ из папки "ТЗ", если они там есть
                string? tzDir = Path.GetDirectoryName(ExcelFile);
                if (!string.IsNullOrEmpty(tzDir) && Directory.Exists(tzDir))
                {
                    string[] extensions = { "pdf", "jpg", "jpeg", "png", "tif", "tiff" };
                    foreach (TechItem item in PurchasedItems)
                    {
                        string clean = item.NumberName.Replace("\u00A0", " ").Trim().ToLower();
                        if (clean.Length == 0) continue;

                        foreach (string ext in extensions)
                            foreach (string file in Directory.EnumerateFiles(tzDir, $"*.{ext}", SearchOption.TopDirectoryOnly))
                            {
                                string name = Path.GetFileNameWithoutExtension(file).Replace("\u00A0", " ").Trim().ToLower();
                                if (!(name + " ").Contains(clean + " ")) continue;
                                string dest = Path.Combine(dir, Path.GetFileName(file));
                                if (!File.Exists(dest)) File.Copy(file, dest);
                            }
                    }
                }
            }
            catch (Exception ex)
            {
                // не роняем обработку заявки из-за списка ПКИ
                System.Diagnostics.Trace.WriteLine($"⚠️ Не удалось создать список ПКИ: {ex.Message}");
            }
        }
    }


    public class TechItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public void OnPropertyChanged([CallerMemberName] string prop = "") =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(prop));

        private string numberName = null!;
        public string NumberName
        {
            get => numberName;
            set { if (numberName != value) { numberName = value; OnPropertyChanged(); } }
        }

        private string profile = string.Empty;
        public string Profile
        {
            get => profile;
            set { if (profile != value) { profile = value; OnPropertyChanged(); } }
        }

        private string sizes = null!;
        public string Sizes
        {
            get => sizes;
            set { if (sizes != value) { sizes = value; OnPropertyChanged(); } }
        }

        private string material = "";
        public string Material
        {
            get => material;
            set { if (material != value) { material = value; OnPropertyChanged(); } }
        }

        private string destiny = null!;
        public string Destiny
        {
            get => destiny;
            set { if (destiny != value) { destiny = value; OnPropertyChanged(); } }
        }

        private string count = null!;
        public string Count
        {
            get => count;
            set { if (count != value) { count = value; OnPropertyChanged(); } }
        }

        private string route = null!;
        public string Route
        {
            get => route;
            set { if (route != value) { route = value; OnPropertyChanged(); } }
        }

        private string hasMaterial = null!;
        public string HasMaterial
        {
            get => hasMaterial;
            set { if (hasMaterial != value) { hasMaterial = value; OnPropertyChanged(); } }
        }

        private string originalName = null!;
        public string OriginalName
        {
            get => originalName;
            set { if (originalName != value) { originalName = value; OnPropertyChanged(); } }
        }

        private string textMarking = string.Empty;
        public string TextMarking
        {
            get => textMarking;
            set { if (textMarking != value) { textMarking = value; OnPropertyChanged(); } }
        }

        private PartType _partType = PartType.Unknown;
        public PartType PartType
        {
            get => _partType;
            set => _partType = value;
        }

        [Browsable(false)]
        public double Width { get; set; }

        [Browsable(false)]
        public double Height { get; set; }

        [Browsable(false)]
        public double Thickness { get; set; }

        [Browsable(false)]
        public float Way { get; set; }

        [Browsable(false)]
        public int Pinhole { get; set; }

        [Browsable(false)]
        public bool IsGenerated { get; set; } = false;

        [Browsable(false)]
        public string PathToModel { get; set; } = null!;

        [Browsable(false)]
        public string PathToScan { get; set; } = null!;

        private bool _drawingFound = false;

        [Browsable(false)]
        public bool DrawingFound
        {
            get => _drawingFound;
            set => _drawingFound = value;
        }

        public PathGeometry? DisplayGeometry { get; set; }

        public PathGeometry? CalculationGeometry { get; set; }

        public double VisualStrokeThickness
        {
            get
            {
                if (DisplayGeometry?.Bounds is Rect bounds && !bounds.IsEmpty)
                {
                    double sourceSize = Math.Max(bounds.Width, bounds.Height);
                    if (sourceSize > 0)
                    {
                        double targetSize = 80.0;
                        double scale = targetSize / sourceSize;
                        double stroke = 1.0 / scale;
                        return Math.Max(1.0, Math.Min(5.0, stroke));
                    }
                }
                return 1.0;
            }
        }

        private bool _isPurchased;
        /// Признак покупного изделия (ПКИ): не режется, закупается готовым и распределяется по сборкам
        [Browsable(false)]
        public bool IsPurchased
        {
            get => _isPurchased;
            set { if (_isPurchased != value) { _isPurchased = value; OnPropertyChanged(); } }
        }


        // === Конструкторы ===

        public TechItem() { }

        public TechItem(string numberName, string profile, string sizes, string material, string destiny,
            string count, string route, string hasMaterial, string originalName,
            string pathToModel, string isGenerated, string textMarking)
        {
            NumberName = numberName?.Trim() ?? "";
            Profile = profile;
            Sizes = sizes;
            Material = material.ToLower().Contains("ст") ? "" : material;
            Destiny = destiny;
            Count = count;
            Route = route;
            HasMaterial = hasMaterial.ToLower().Contains("дав") ? "Давальч" : "";
            OriginalName = originalName?.Trim() ?? "";
            PathToModel = pathToModel?.Trim() ?? "";
            IsGenerated = isGenerated == "да";
            TextMarking = textMarking;
        }
    }
}