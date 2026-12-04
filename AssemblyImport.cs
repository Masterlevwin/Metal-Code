using ExcelDataReader;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Metal_Code
{
    public class ImportLeaf
    {
        public string Title = "";
        public int Count = 1;
    }

    public class ImportNode
    {
        public string Title = "";
        public int Count = 1;
        public Guid TypeId = Guid.Empty;
        public string Weld = "", Type = "одн", Ral = "", Structure = "глян";
        public List<ImportLeaf> Leaves = new();
        public List<ImportNode> Children = new();
    }

    public class RequestAlias
    {
        public string NumberName = "", OriginalName = "", ModelName = "", Material = "";
        public float Destiny;
    }

    public class ImportModel
    {
        public List<ImportNode> Roots = new();
        public string LooseWeld = "", LooseWeldType = "одн", LooseRal = "", LooseStructure = "глян";
        public List<RequestAlias> Aliases = new();
    }

    /// Читает листы «Сборки» и «Заявка» из файла заявки (режим расчёта, без RequestControl).
    public static class AssemblySheetIO
    {
        public static ImportModel? Read(string path)
        {
            if (!File.Exists(path)) return null;
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = ExcelReaderFactory.CreateReader(stream);
            DataSet ds = reader.AsDataSet();

            DataTable? sheet = ds.Tables.Cast<DataTable>().FirstOrDefault(t => t.TableName == "Сборки")
                               ?? (ds.Tables.Count > 2 ? ds.Tables[2] : null);
            if (sheet == null || sheet.Rows.Count < 3) return null;

            var model = new ImportModel();
            var nodes = new Dictionary<int, ImportNode>();

            for (int i = 2; i < sheet.Rows.Count; i++)
            {
                object[] c = sheet.Rows[i].ItemArray!;
                if (c.Length < 5) continue;
                string kind = Cell(c, 2);

                switch (kind)
                {
                    case "Сварка (общ):":
                        model.LooseWeld = Cell(c, 3);
                        model.LooseWeldType = Cell(c, 4);
                        continue;
                    case "Окраска (общ):":
                        model.LooseRal = Cell(c, 3);
                        model.LooseStructure = Cell(c, 4);
                        continue;
                }

                if (kind != "Сборка" && kind != "Деталь") continue;

                string title = Cell(c, 3);
                if (title.Length == 0) continue;
                int count = Math.Max(1, (int)MainWindow.Parser(Cell(c, 4)));
                int parentId = (int)MainWindow.Parser(Cell(c, 10));

                if (kind == "Сборка")
                {
                    int id = (int)MainWindow.Parser(Cell(c, 9));
                    var node = new ImportNode
                    {
                        Title = title,
                        Count = count,
                        Weld = Cell(c, 5),
                        Type = string.IsNullOrWhiteSpace(Cell(c, 6)) ? "одн" : Cell(c, 6),
                        Ral = Cell(c, 7),
                        Structure = string.IsNullOrWhiteSpace(Cell(c, 8)) ? "глян" : Cell(c, 8)
                    };
                    if (Guid.TryParse(Cell(c, 11), out Guid tid)) node.TypeId = tid;

                    if (id > 0) nodes[id] = node;
                    if (parentId > 0 && nodes.TryGetValue(parentId, out var parent)) parent.Children.Add(node);
                    else model.Roots.Add(node);
                }
                else
                {
                    if (parentId > 0 && nodes.TryGetValue(parentId, out var owner))
                        owner.Leaves.Add(new ImportLeaf { Title = title, Count = count });
                }
            }

            // Алиасы имён из листа «Заявка»
            if (ds.Tables.Count > 0)
            {
                DataTable req = ds.Tables[0];
                for (int i = 1; i < req.Rows.Count; i++)
                {
                    object[] c = req.Rows[i].ItemArray!;
                    string number = Cell(c, 1);
                    if (number.Length == 0 || number == "№ чертежа") continue;
                    model.Aliases.Add(new RequestAlias
                    {
                        NumberName = number,
                        Material = Cell(c, 4),
                        Destiny = MainWindow.Parser(Cell(c, 5)),
                        OriginalName = Cell(c, 9),
                        ModelName = Path.GetFileNameWithoutExtension(Cell(c, 10))
                    });
                }
            }

            return model.Roots.Count > 0 ? model : null;
        }

        private static string Cell(object[] c, int i) => i < c.Length ? $"{c[i]}".Trim() : "";
    }

    /// Нормализация и нечёткое сопоставление наименований деталей.
    public static class TitleMatcher
    {
        public static string Normalize(string? s, IEnumerable<string>? metals = null)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string t = s.Replace('\u00A0', ' ').Trim();

            // ⭐ Убираем ТОЛЬКО известные расширения файлов в конце строки.
            // Path.GetFileNameWithoutExtension здесь применять НЕЛЬЗЯ:
            // "БВ 0,25.02-Дно s16 n50" → "БВ 0,25" (точка внутри номера принимается за расширение)
            t = Regex.Replace(t, @"\.(dxf|dwg|igs|iges|step|stp|sldprt|slddrw|pdf|xlsx|xls|jpg|jpeg|png)$",
                              "", RegexOptions.IgnoreCase);

            t = t.ToLowerInvariant();

            if (metals != null)
                foreach (var m in metals)
                    if (!string.IsNullOrWhiteSpace(m))
                        t = Regex.Replace(t, Regex.Escape(m.ToLowerInvariant()), " ");

            t = Regex.Replace(t, @"\(\s*грав\s*\)", " ");
            t = Regex.Replace(t, @"(?<!\p{L})[nsн]\s*\d+(?:[.,]\d+)?(?!\p{L})", " ");
            t = t.Replace('х', 'x').Replace('×', 'x');
            t = Regex.Replace(t, @"[^\p{L}\p{Nd}]+", " ");
            return Regex.Replace(t, @"\s+", " ").Trim();
        }

        public static int Score(string a, string b)
        {
            if (a.Length == 0 || b.Length == 0) return 0;
            if (a == b) return 100;
            if (a.Replace(" ", "") == b.Replace(" ", "")) return 88;

            var ta = a.Split(' ', StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x).ToArray();
            var tb = b.Split(' ', StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x).ToArray();
            if (ta.SequenceEqual(tb)) return 92;

            if ((" " + a + " ").Contains(" " + b + " ") || (" " + b + " ").Contains(" " + a + " ")) return 78;

            int max = Math.Max(a.Length, b.Length);
            int sim = (int)Math.Round(100.0 * (max - Levenshtein(a, b)) / max);
            return sim >= 65 ? sim - 10 : 0;
        }

        /// Ключи, по которым ищем деталь заявки среди нарезанных деталей.
        public static List<string> KeysFor(string leafTitle, ImportModel model, IEnumerable<string> metals)
        {
            var keys = new List<string> { Normalize(leafTitle, metals) };
            string n = Normalize(leafTitle, metals);
            var alias = model.Aliases.FirstOrDefault(a =>
                Normalize(a.NumberName, metals) == n || Normalize(a.OriginalName, metals) == n);
            if (alias != null)
            {
                keys.Add(Normalize(alias.NumberName, metals));
                keys.Add(Normalize(alias.OriginalName, metals));
                keys.Add(Normalize(alias.ModelName, metals));
            }
            return keys.Where(k => k.Length > 0).Distinct().ToList();
        }

        public static RequestAlias? FindAlias(string leafTitle, ImportModel model, IEnumerable<string> metals)
        {
            string n = Normalize(leafTitle, metals);
            return model.Aliases.FirstOrDefault(a =>
                Normalize(a.NumberName, metals) == n || Normalize(a.OriginalName, metals) == n);
        }

        private static int Levenshtein(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                                       d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
    }
}