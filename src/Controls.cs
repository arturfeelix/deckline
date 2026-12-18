namespace Deckline
{
    // Como a pessoa prefere mexer na barra. "scroll": a rodinha ajusta e o clique e um atalho.
    // "clique": a rodinha nao muda nada e o clique abre o painel. "livre": item por item.
    // Itens: vol, brilho, som (dispositivo), mic (microfone), entrada (monitor)
    public static class Controls
    {
        public const string Scroll = "scroll", Click = "clique", Custom = "livre";

        public static string Mode
        {
            get { string m = Config.Get("controles", Scroll); return m == Click || m == Custom ? m : Scroll; }
        }

        public static bool Wheel(string item)
        {
            return Mode == Scroll || (Mode == Custom && Config.Bool("scroll." + item, true));
        }

        // true = o clique abre o painel ou a lista; false = faz a acao direta (mudo, proximo dispositivo, mudar a tela)
        public static bool ClickOpens(string item)
        {
            bool usual = item == "som" || item == "mic" || item == "brilho";
            return Mode == Click || (Mode == Custom ? Config.Bool("painel." + item, usual) : usual);
        }
    }
}
