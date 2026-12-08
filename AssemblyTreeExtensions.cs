using System;
using System.Collections.Generic;

namespace Metal_Code
{
    public static class AssemblyTreeExtensions
    {
        // Обход дерева с уровнем вложенности — для КП/Excel/комплектации
        public static IEnumerable<(Assembly Node, int Level)> Flatten(this IEnumerable<Assembly> roots, int level = 0)
        {
            foreach (var a in roots)
            {
                yield return (a, level);
                foreach (var t in a.SubAssemblies.Flatten(level + 1)) yield return t;
            }
        }

        /// Отступ для документов: "— — Наименование"
        public static string Indent(int level) => level == 0 ? "" : new string('–', level) + " ";

        private const int PartDigits = 2;   // разрядность номера детали после дефиса

        /// <summary>
        /// Обход дерева для документов: строка узла → его детали → дочерние узлы.
        /// includeParticle — фильтр (скрытые детали не нумеруются, чтобы не было дырок).
        /// numberRoots — ставить true, если изделию тоже нужен номер "&lt;1&gt;".
        /// </summary>
        public static IEnumerable<AssemblyExportRow> EnumerateForExport(
            this IEnumerable<Assembly> roots,
            Func<Particle, bool>? includeParticle = null,
            bool numberRoots = false)
        {
            int product = 0;
            foreach (Assembly root in roots)
            {
                product++;
                var counters = new Dictionary<int, int>();   // уровень → счётчик внутри изделия
                foreach (var row in Walk(root, product, product.ToString(), 0, counters, includeParticle, numberRoots))
                    yield return row;
            }
        }

        private static IEnumerable<AssemblyExportRow> Walk(
            Assembly node, int product, string parentNumber, int level,
            Dictionary<int, int> counters, Func<Particle, bool>? include, bool numberRoots)
        {
            string number, label;
            if (level == 0)
            {
                number = product.ToString();
                label = numberRoots ? $"<{number}>" : "";
            }
            else
            {
                counters.TryGetValue(level, out int c);
                int idx = c + 1;
                counters[level] = idx;
                int width = Math.Max(2, level + 1);          // уровень 1 → 01, уровень 2 → 001
                //number = $"{product}.{idx.ToString().PadLeft(width, '0')}";
                number = $"{parentNumber}.{idx.ToString().PadLeft(width, '0')}";    // Альтернатива (иерархический путь)
                label = $"<{number}>";
            }

            yield return new AssemblyExportRow
            {
                Node = node,
                Level = level,
                Number = number,
                Label = label,
                Title = node.Title ?? "",
                Count = node.Count
            };

            int partIdx = 0;
            foreach (Particle p in node.Particles)
            {
                if (include != null && !include(p)) continue;
                partIdx++;
                string pnum = $"{number}-{partIdx.ToString().PadLeft(PartDigits, '0')}";
                yield return new AssemblyExportRow
                {
                    Node = node,
                    Particle = p,
                    Level = level + 1,
                    Number = pnum,
                    Label = $"<{pnum}>",
                    Title = p.Title ?? "",
                    Count = p.Count
                };
            }

            foreach (Assembly sub in node.SubAssemblies)
                foreach (var row in Walk(sub, product, number, level + 1, counters, include, numberRoots))
                    yield return row;
        }
    }


    /// Строка дерева сборок, подготовленная для вывода в документы.
    public sealed class AssemblyExportRow
    {
        public Assembly Node = null!;      // узел-владелец (для детали — её сборка)
        public Particle? Particle;         // null, если строка — сама сборка
        public int Level;                  // 0 — корневое изделие
        public string Number = "";         // "1", "1.01", "1.01-01"
        public string Label = "";          // "<1.01>"
        public string Title = "";
        public int Count;

        public bool IsParticle => Particle != null;
        public bool IsRoot => Particle == null && Level == 0;
        public string DisplayName => string.IsNullOrEmpty(Label) ? Title : $"{Label} {Title}";
    }
}