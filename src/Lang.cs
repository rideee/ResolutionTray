using System;
using System.Globalization;

namespace ResolutionTray
{
    internal enum Language { System = 0, Polish = 1, English = 2 }

    // Tłumaczenia: każdy tekst w kodzie ma wersję polską i angielską - L.T("Polski", "English").
    internal static class L
    {
        private static Language _setting = AppSettings.Language;

        public static event EventHandler Changed;

        public static Language Setting { get { return _setting; } }

        public static bool IsPolish
        {
            get
            {
                if (_setting == Language.Polish) return true;
                if (_setting == Language.English) return false;
                return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl";
            }
        }

        public static string T(string polish, string english)
        {
            return IsPolish ? polish : english;
        }

        public static void Set(Language language)
        {
            if (language == _setting) return;
            _setting = language;
            AppSettings.Language = language;
            EventHandler h = Changed;
            if (h != null) h(null, EventArgs.Empty);
        }

        // Odmiana liczebników: 1 tryb, 2 tryby, 5 trybów / 1 mode, 2 modes.
        public static string Count(int n, string plOne, string plFew, string plMany, string enOne, string enMany)
        {
            if (!IsPolish) return n + " " + (n == 1 ? enOne : enMany);
            if (n == 1) return n + " " + plOne;
            int m10 = n % 10, m100 = n % 100;
            if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return n + " " + plFew;
            return n + " " + plMany;
        }
    }
}
