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
- **Sound:** volume, and switching the sound output (speakers, headphones) and microphone with the mouse wheel or from a list.
- **Monitor:** brightness and input switching (for example, from the PC to a game console) through the monitor itself, without pressing its buttons. The monitor needs DDC/CI turned on.
- **Taskbar:** scrolling over an app's icon changes only that app's volume; middle-click closes the app.
- **Desktop:** double-clicking an empty spot hides or shows the icons.
- **Keyboard shortcuts** for volume, brightness, sound device, monitor input and showing or hiding the bar.
- **Themes** Standard, Colorful and Dracula, in light and dark modes, in Portuguese or English.
- Works with the taskbar at the bottom, the top or the sides. Items can be rearranged by dragging.

### How to install

Download one of the two options from the [Releases](../../releases/latest) page:

| File | For |
|---|---|
| `Deckline-x.y.z-Setup.exe` | Regular install. Adds a Start menu shortcut and shows up in "Add or remove programs". No administrator needed. |
| `Deckline-x.y.z-portatil.zip` | Portable version. Unzip it anywhere and open `Deckline.exe`. Settings stay in the same folder. |

**Windows warning:** since the app has no paid digital signature, Windows may show "Windows protected your PC". Click **More info** and then **Run anyway**.

**Requirements:** Windows 10 or 11 with .NET Framework 4.8, which already comes with Windows. Nothing else to install.

### How to use

- **Right-click** the bar to open the menu: settings, attach to the taskbar, compact mode, arrange items.
- **Drag** the bar onto the taskbar to attach it, or anywhere on the screen to let it float.
- In the **settings** you choose what shows, the theme, the language and how the mouse controls each item (wheel, click or your own mix).

### Privacy

Deckline does not use the internet and sends no data. Everything stays on your PC, in a `Deckline.ini` file.

### Building from source

Nothing to install: the compiler already comes with Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1      # builds dist\Deckline.exe
powershell -ExecutionPolicy Bypass -File release.ps1    # builds the installer and the zip in release\
```

The demo video lives in the `demo` folder (needs Node.js): `npm install`, then `npm run mp4`.

---

## Português

Uma barra pequena e leve para o Windows, que fica em cima da barra de tarefas ou solta na tela e mostra o que importa no dia a dia.

### Por que o Deckline existe

O Deckline foi feito para dar **acesso mais rápido e acessível** a coisas que no Windows ficam escondidas em vários menus: volume, saída de som, microfone, brilho e entrada do monitor, bateria dos aparelhos. Tudo fica a um gesto de distância, direto na barra de tarefas: **é só passar o mouse e rolar o scroll**, ou usar um clique ou um atalho de teclado. Menos cliques, menos janelas e menos procura.

### O que ela faz

- **Desempenho:** uso do processador (CPU), da placa de vídeo (GPU) e da memória (RAM), e velocidade da internet. Muda de cor quando a CPU ou a GPU esquentam.
- **Bateria:** controles (Xbox, PlayStation, Switch Pro e 8BitDo), fones Bluetooth, fones e mouses Logitech, e aparelhos que informam a bateria pelo padrão do Windows.
- **Som:** volume, troca da saída de som (caixa, fone) e do microfone com o scroll do mouse ou pela lista.
- **Monitor:** brilho e troca da entrada (por exemplo, do PC para o videogame) pelo próprio monitor, sem apertar os botões dele. O monitor precisa ter a opção DDC/CI ligada.
- **Barra de tarefas:** scroll em cima do ícone de um programa muda só o volume dele; clique do scroll fecha o programa.
- **Área de trabalho:** clique duplo num espaço vazio esconde ou mostra os ícones.
- **Atalhos de teclado** para volume, brilho, dispositivo de som, entrada do monitor e mostrar ou ocultar a barra.
- **Temas** Padrão, Colorido e Drácula, nos modos claro e escuro, com idioma português ou inglês.
- Funciona com a barra de tarefas embaixo, no topo ou nas laterais. Os itens podem ser reorganizados arrastando.

### Como instalar

Baixe na página de [versões (Releases)](../../releases/latest) uma das duas opções:

| Arquivo | Para quem |
|---|---|
| `Deckline-x.y.z-Setup.exe` | Instalação normal. Cria atalho no menu Iniciar e aparece em "Adicionar ou remover programas". Não pede administrador. |
| `Deckline-x.y.z-portatil.zip` | Versão portátil. Descompacte onde quiser e abra o `Deckline.exe`. As configurações ficam na mesma pasta. |

**Aviso do Windows:** como o programa não tem assinatura digital paga, o Windows pode mostrar "O Windows protegeu o computador". Clique em **Mais informações** e depois em **Executar assim mesmo**.

**Requisitos:** Windows 10 ou 11 com o .NET Framework 4.8, que já vem no Windows. Não precisa instalar mais nada.

### Como usar

- **Clique com o botão direito** na barra para abrir o menu: configurações, anexar à barra de tarefas, modo compacto, organizar os itens.
- **Arraste** a barra para cima da barra de tarefas para anexá-la, ou para qualquer lugar da tela para deixá-la solta.
- Nas **configurações** você escolhe o que aparece, o tema, o idioma e como o mouse controla cada item (scroll, clique ou do seu jeito).

### Privacidade

O Deckline não usa internet e não envia nenhum dado. Tudo fica no seu PC, num arquivo `Deckline.ini`.

### Compilar a partir do código

Não precisa instalar nada: o compilador já vem no Windows.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1      # gera dist\Deckline.exe
powershell -ExecutionPolicy Bypass -File release.ps1    # gera o instalador e o zip em release\
```

O vídeo de demonstração fica na pasta `demo` (precisa do Node.js): `npm install` e depois `npm run mp4`.

---

## License / Licença

**EN:** Open source under the [GPL-3.0](LICENSE) license. You can use, study, change and share it; anyone who distributes a modified version must also release its source code under the same license.

**PT:** Código aberto sob a licença [GPL-3.0](LICENSE). Você pode usar, estudar, mudar e compartilhar; quem distribuir uma versão modificada precisa abrir o código dela também, com a mesma licença.
