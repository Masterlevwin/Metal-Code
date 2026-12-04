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
    }
}