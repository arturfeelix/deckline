using System.Globalization;

namespace Deckline
{
    // Idioma da interface. Os dois textos ficam juntos no ponto de uso: T("portugues", "ingles").
    // Assim nao ha arquivo de traducao para esquecer, e o compilador cobra o segundo texto.
    public static class Lang
    {
        public const string Pt = "pt", En = "en";
        static volatile bool english;

        public static string Current { get { return english ? En : Pt; } }
        // Numeros com virgula ou ponto, conforme o idioma
        public static readonly CultureInfo PtNumbers = CultureInfo.GetCultureInfo("pt-BR"), EnNumbers = CultureInfo.GetCultureInfo("en-US");
        public static CultureInfo Numbers { get { return english ? EnNumbers : PtNumbers; } }

        // Sem escolha gravada, acompanha o Windows: portugues continua em portugues, o resto do mundo ve ingles
        public static void Load()
        {
            string l = Config.Get("idioma", "");
            english = l == En || (l != Pt && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "pt");
        }

        public static string T(string pt, string en) { return english ? en : pt; }
    }
}
