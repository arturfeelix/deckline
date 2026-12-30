# Deckline

**[English](#english) · [Português](#português)**

![Deckline demo / Demonstração do Deckline](docs/demo.gif)

🎬 [Watch in high quality (MP4)](docs/demo.mp4) · [Ver em alta qualidade (MP4)](docs/demo.mp4) — *illustrative animation / animação ilustrativa*

> 🤖 **This project was made entirely with artificial intelligence.** All the code, testing and text were written by Claude (Anthropic), guided by a person who does not code.
>
> 🤖 **Este projeto foi feito inteiramente com inteligência artificial.** Todo o código, os testes e os textos foram escritos pelo Claude (Anthropic), guiados por uma pessoa que não programa.

---

## English

A quick-access bar for Windows that sits on the taskbar or floats on the screen, putting everyday controls and info one scroll away.

### Why Deckline exists

Deckline was made to give **faster, more accessible control** over things Windows hides across several menus: volume, sound output, microphone, monitor brightness and input, and device batteries. Everything is one gesture away, right on the taskbar: **just hover and scroll the mouse wheel**, or use a click or a keyboard shortcut. Fewer clicks, fewer windows, less searching.

### What it does

- **Performance:** processor (CPU), graphics card (GPU) and memory (RAM) usage, plus internet speed. Changes color when the CPU or GPU get hot.
- **Battery:** controllers (Xbox, PlayStation, Switch Pro and 8BitDo), Bluetooth headphones, Logitech headsets and mice, and devices that report their battery through the Windows standard.
- **Sound:** volume, and switching the sound output (speakers, headphones) and microphone with the mouse wheel or from a list. The list also shows the volume of each app.
- **Monitor:** brightness and input switching (for example, from the PC to a game console) through the monitor itself, without pressing its buttons. The monitor needs DDC/CI turned on.
- **Taskbar:** scrolling over an app's icon changes only that app's volume; middle-click closes the app. Scrolling on the left, center or right of the taskbar (empty spots and the clock included) changes the main volume or the brightness: you choose for each part.
- **Clock:** an optional clock like the Windows one; clicking it opens the Windows calendar. You choose time, date and seconds.
- **Weather:** an optional item with the temperature and current conditions in the city you choose; clicking it shows the forecast for the next days. Data from [Open-Meteo.com](https://open-meteo.com/) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)).
- **Windows tray (Windows 11):** hide the clock, the hidden icons arrow, volume, network or the microphone indicator, and drop Deckline over the tray so the Windows icons make room for it.
- **Desktop:** double-clicking an empty spot hides or shows the icons. The arrow on shortcut icons can also be removed.
- **Right-click menu (Windows 11):** opens the full list right away, without "Show more options".
- **Keyboard shortcuts** for volume, brightness, sound device, monitor input and showing or hiding the bar.
- **Themes** Standard, Colorful and Dracula, in light and dark modes, in Portuguese or English.
- **Updates in one click:** Deckline lets you know when a new version is out, and the **Update** button does the rest.
- Works with the taskbar at the bottom, the top or the sides. Items can be rearranged by dragging.
- **Three bar sizes:** normal, compact and ultra-compact.

### How to install

Download one of the two options from the [Releases](../../releases/latest) page:

| File | For |
|---|---|
| `Deckline-x.y.z-Setup.exe` | Regular install. Adds a Start menu shortcut and shows up in "Add or remove programs". No administrator needed. |
| `Deckline-x.y.z-portable.zip` | Portable version. Unzip it anywhere and open `Deckline.exe`. Settings stay in the same folder. |

**Windows warning:** since the app has no paid digital signature, Windows may show "Windows protected your PC". Click **More info** and then **Run anyway**.

**Requirements:** Windows 10 or 11 with .NET Framework 4.8, which already comes with Windows. Nothing else to install.

**Updating:** from version 1.1.0 on, Deckline updates itself: open the settings, **General → Updates**, and click **Update**. See what changed in each version in the [changelog](CHANGELOG.md).

### How to use

- **Right-click** the bar to open the menu: settings, attach to the taskbar, bar size, arrange items.
- **Drag** the bar onto the taskbar to attach it, or anywhere on the screen to let it float.
- In the **settings** you choose what shows, the theme, the language and how the mouse controls each item (wheel, click or your own mix).

### Privacy

Deckline has no account, ads or usage tracking. It only goes online for:

- **Updates:** asks GitHub, once a day, whether there is a new version (you can turn this off in the settings), and downloads it when you click **Update**.
- **Weather, only if you turn it on:** checks [Open-Meteo.com](https://open-meteo.com/) every 30 minutes. It sends only the city you search for and its approximate coordinates; Deckline does not detect your location.

As with any website, these services see your internet address (IP). Your settings stay on your PC, in a `Deckline.ini` file.

### Building from source

Nothing to install for the program itself: the compiler already comes with Windows. The small tray helper (`tap\`, C++) needs the Visual Studio Build Tools with C++; `release.ps1` builds it too.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1      # builds dist\Deckline.exe
powershell -ExecutionPolicy Bypass -File release.ps1    # builds the installer and the zip in release\
```

---

## Português

Uma barra de acesso rápido para o Windows, que fica em cima da barra de tarefas ou solta na tela e deixa os controles e as informações do dia a dia a um scroll de distância.

### Por que o Deckline existe

O Deckline foi feito para dar **acesso mais rápido e acessível** a coisas que no Windows ficam escondidas em vários menus: volume, saída de som, microfone, brilho e entrada do monitor, bateria dos aparelhos. Tudo fica a um gesto de distância, direto na barra de tarefas: **é só passar o mouse e rolar o scroll**, ou usar um clique ou um atalho de teclado. Menos cliques, menos janelas e menos procura.

### O que ela faz

- **Desempenho:** uso do processador (CPU), da placa de vídeo (GPU) e da memória (RAM), e velocidade da internet. Muda de cor quando a CPU ou a GPU esquentam.
- **Bateria:** controles (Xbox, PlayStation, Switch Pro e 8BitDo), fones Bluetooth, fones e mouses Logitech, e aparelhos que informam a bateria pelo padrão do Windows.
- **Som:** volume, troca da saída de som (caixa, fone) e do microfone com o scroll do mouse ou pela lista. A lista também mostra o volume de cada programa.
- **Monitor:** brilho e troca da entrada (por exemplo, do PC para o videogame) pelo próprio monitor, sem apertar os botões dele. O monitor precisa ter a opção DDC/CI ligada.
- **Barra de tarefas:** scroll em cima do ícone de um programa muda só o volume dele; clique do scroll fecha o programa. Scroll na esquerda, no centro ou na direita da barra de tarefas (inclusive nos espaços vazios e no relógio) muda o volume geral ou o brilho: você escolhe para cada parte.
- **Relógio:** um relógio opcional igual ao do Windows; clicar nele abre o calendário do Windows. Você escolhe hora, data e segundos.
- **Clima:** um item opcional com a temperatura e o tempo atual na cidade que você escolher; clicar nele mostra a previsão dos próximos dias. Dados da [Open-Meteo.com](https://open-meteo.com/) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)).
- **Bandeja do Windows (Windows 11):** esconda o relógio, a seta dos ícones ocultos, o volume, a rede ou o aviso do microfone, e solte o Deckline em cima da bandeja para os ícones do Windows abrirem espaço para ele.
- **Área de trabalho:** clique duplo num espaço vazio esconde ou mostra os ícones. Também é possível remover a seta dos atalhos.
- **Menu do botão direito (Windows 11):** abre a lista completa direto, sem "Mostrar mais opções".
- **Atalhos de teclado** para volume, brilho, dispositivo de som, entrada do monitor e mostrar ou ocultar a barra.
- **Temas** Padrão, Colorido e Drácula, nos modos claro e escuro, com idioma português ou inglês.
- **Atualização com um clique:** o Deckline avisa quando sai uma versão nova, e o botão **Atualizar** faz o resto.
- Funciona com a barra de tarefas embaixo, no topo ou nas laterais. Os itens podem ser reorganizados arrastando.
- **Três tamanhos de barra:** normal, compacto e ultracompacto.

### Como instalar

Baixe na página de [versões (Releases)](../../releases/latest) uma das duas opções:

| Arquivo | Para quem |
|---|---|
| `Deckline-x.y.z-Setup.exe` | Instalação normal. Cria atalho no menu Iniciar e aparece em "Adicionar ou remover programas". Não pede administrador. |
| `Deckline-x.y.z-portable.zip` | Versão portátil. Descompacte onde quiser e abra o `Deckline.exe`. As configurações ficam na mesma pasta. |

**Aviso do Windows:** como o programa não tem assinatura digital paga, o Windows pode mostrar "O Windows protegeu o computador". Clique em **Mais informações** e depois em **Executar assim mesmo**.

**Requisitos:** Windows 10 ou 11 com o .NET Framework 4.8, que já vem no Windows. Não precisa instalar mais nada.

**Atualizar:** a partir da versão 1.1.0, o Deckline se atualiza sozinho: abra as configurações, **Geral → Atualizações**, e clique em **Atualizar**. Veja o que mudou em cada versão no [histórico de versões](CHANGELOG.md).

### Como usar

- **Clique com o botão direito** na barra para abrir o menu: configurações, anexar à barra de tarefas, tamanho da barra, organizar os itens.
- **Arraste** a barra para cima da barra de tarefas para anexá-la, ou para qualquer lugar da tela para deixá-la solta.
- Nas **configurações** você escolhe o que aparece, o tema, o idioma e como o mouse controla cada item (scroll, clique ou do seu jeito).

### Privacidade

O Deckline não tem cadastro, anúncios nem rastreamento de uso. Ele só usa a internet para:

- **Atualizações:** pergunta ao GitHub, uma vez por dia, se há versão nova (é possível desativar nas configurações) e a baixa quando você clica em **Atualizar**.
- **Clima, somente se você ativar:** consulta a [Open-Meteo.com](https://open-meteo.com/) a cada 30 minutos. Envia apenas a cidade pesquisada e as coordenadas aproximadas dela; o Deckline não detecta a sua localização.

Como em qualquer site, esses serviços veem o seu endereço de internet (IP). As suas configurações ficam no seu PC, num arquivo `Deckline.ini`.

### Compilar a partir do código

Para o programa em si não precisa instalar nada: o compilador já vem no Windows. O componente da bandeja (`tap\`, C++) precisa das Ferramentas de Build do Visual Studio com C++; o `release.ps1` também o compila.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1      # gera dist\Deckline.exe
powershell -ExecutionPolicy Bypass -File release.ps1    # gera o instalador e o zip em release\
```

---

## License / Licença

**EN:** Open source under the [GPL-3.0](LICENSE) license. You can use, study, change and share it; anyone who distributes a modified version must also release its source code under the same license.

**PT:** Código aberto sob a licença [GPL-3.0](LICENSE). Você pode usar, estudar, mudar e compartilhar; quem distribuir uma versão modificada precisa abrir o código dela também, com a mesma licença.
