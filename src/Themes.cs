using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Deckline
{
    // Temas. Cada cor tem um nome e os controles so conhecem o nome: trocar de tema nao refaz nenhuma tela.
    // Alem das cores gerais, cada item da barra tem a sua (Cpu, Gpu...) e os numeros de desempenho tambem (CpuN, GpuN...).
    public static class Themes
    {
        public const string Standard = "padrao", Colorful = "colorido", Dracula = "dracula";

        public static string Current
        {
            get { string t = Config.Get("tema", Standard); return t == Colorful || t == Dracula ? t : Standard; }
        }

        static bool Windows(string value)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k != null && Convert.ToInt32(k.GetValue(value, 0)) != 0;
        }
        public static bool TaskbarLight { get { return Windows("SystemUsesLightTheme"); } }

        // Barra solta, paineis e configuracoes. Dracula e um tema escuro por definicao
        public static bool Light
        {
            get
            {
                if (Current == Dracula) return false;
                string m = Config.Get("tema.modo", "auto");
                return m == "claro" || (m != "escuro" && TaskbarLight);
            }
        }

        static readonly string[] Names = { "Bg", "Card", "Fg", "Dim", "Line", "Hover", "Track", "Accent", "OnAccent", "Good", "Warn", "Bad" };
        static readonly string[] Items = { "Cpu", "Gpu", "Ram", "Down", "Up", "Pad", "Sun", "Snd", "Scr", "Dev" };

        const string Dark = "#1E2126 #2A2E35 #F1F3F5 #A3ABB8 #26FFFFFF #16FFFFFF #434954 #4CC2FF #0B1A24 #6CCB7F #FFB84D #FF7B72";
        const string Clear = "#F7F8FA #FFFFFF #1B1D21 #5C636E #22000000 #12000000 #D5D9DF #0067C0 #FFFFFF #0F7536 #A65B00 #C42B1C";
        // Paleta oficial do Dracula; a versao clara (Alucard) so e usada em cima de uma barra de tarefas clara
        // Padrao: o mesmo fundo, com destaque branco (escuro) ou grafite (claro) no lugar do azul
        const string PlainDark = "#1E2126 #2A2E35 #F1F3F5 #A3ABB8 #26FFFFFF #16FFFFFF #434954 #E8EAED #16181C #6CCB7F #FFB84D #FF7B72";
        const string PlainClear = "#F7F8FA #FFFFFF #1B1D21 #5C636E #22000000 #12000000 #D5D9DF #2B2F36 #FFFFFF #0F7536 #A65B00 #C42B1C";
        const string DracDark = "#282A36 #343746 #F8F8F2 #B4AFD6 #33BD93F9 #22BD93F9 #4D5066 #BD93F9 #282A36 #50FA7B #FFB86C #FF7D7D";
        const string DracClear = "#FFFBEB #FFFFFF #1F1F1F #5F5873 #33644AC9 #1A644AC9 #CFCFDE #644AC9 #FFFFFF #14710A #A34D14 #C03324";

        // Uma cor para cada item, longe das vizinhas (medido em OKLab), para reconhecer cada icone so pela cor
        const string ColorDark = "#64A8FF #4FCF8B #B394FF #B9E356 #FF8FB8 #FF9A52 #FFDB57 #4DD9EE #DCE3EC #EE8BF0";
        const string ColorClear = "#0A5FB4 #0F7048 #6D3BC0 #567300 #C2246B #B04408 #7F5D00 #006F80 #48525F #A0229A";
        // Cores oficiais; so o azul do volume e criado. As setas da internet repetem a do controle e a da saida de som
        const string DracItemsDark = "#BD93F9 #FF79C6 #8BE9FD #50FA7B #FFB86C #50FA7B #F1FA8C #8BA4F5 #F8F8F2 #FFB86C";
        const string DracItemsClear = "#644AC9 #A3144D #036A96 #14710A #A34D14 #14710A #7A6410 #3557B7 #1F1F1F #A34D14";

        public static ResourceDictionary Colors(string theme, bool light)
        {
            var r = new ResourceDictionary();
            string[] basic = (theme == Dracula ? (light ? DracClear : DracDark) : theme == Colorful ? (light ? Clear : Dark) : light ? PlainClear : PlainDark).Split(' ');
            for (int i = 0; i < Names.Length; i++) r[Names[i]] = Brush(basic[i]);
            string[] items = theme == Colorful ? (light ? ColorClear : ColorDark).Split(' ') : theme == Dracula ? (light ? DracItemsClear : DracItemsDark).Split(' ') : null;
            for (int i = 0; i < Items.Length; i++)
            {
                r[Items[i]] = items == null ? r["Dim"] : Brush(items[i]);
                r[Items[i] + "N"] = items == null ? r["Fg"] : r[Items[i]];
            }
            return r;
        }

        static Brush Brush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }

        // Nos temas com cor, o numero de desempenho muda para laranja quando esta perto do limite
        public static string Load(string item, int percent) { return percent >= 90 && Current != Standard ? "Warn" : item + "N"; }
    }
}
