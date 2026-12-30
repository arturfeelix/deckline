# Changelog / Histórico de versões

**[English](#english) · [Português](#português)**

---

## English

### 1.7.0

**New**

- **Weather on the bar.** An optional item with the temperature and an icon that follows the current conditions: sun, clouds, rain, storm. Click it to see what it feels like, humidity, wind, and the forecast for today and the next three days, with chance of rain, low and high.
  - It starts off. Turn it on in **Settings → Bar → Weather** and search for your city. You can use °C or °F.
  - The data comes from [Open-Meteo.com](https://open-meteo.com/), a free service that needs no account. While the weather is on, Deckline checks it every 30 minutes and sends only the city you search for and its approximate coordinates. With it off, nothing is requested.
- **The three bar sizes in the right-click menu.** Normal, compact and ultra-compact are now side by side, with the current one highlighted. Before, the menu only switched between two of them.

**Improved**

- **Internet speed lines up with the other items.** The text now aligns according to its position on the bar, and the empty space beside it is gone when the bar is on the left side of the taskbar.

**Updating:** if you have 1.1.0 or later, open **Settings → General → Updates** and click **Update**.

### 1.6.0

**New**

- **Remove the arrow from shortcuts.** Hides the arrow Windows shows in the corner of shortcut icons, on the desktop and in folders. Shortcuts work as before. Turn it on in **Settings → Windows → Desktop**.
  - It starts off. It is a setting of Windows itself and applies to every user of the PC, so Windows asks for administrator permission.
  - File Explorer has to restart to apply it: Deckline shows a button for that, and it also applies after you restart the PC.
  - Turn it off in the same place to bring the arrow back. Uninstalling Deckline also restores it, with the same permission.

**Improved**

- **Clearer texts throughout the program**, in Portuguese and English. Some options have new names, but they work the same way.

**Updating:** if you have 1.1.0 or later, open **Settings → General → Updates** and click **Update**.

### 1.5.0

**New**

- **Volume of each app in the sound panel.** Next to the sound output in use there is now a small arrow. Click it to list the apps, each with its own volume, percentage and mute button, without opening the Windows settings.
  - It is the same volume Windows uses, so a change made in one place shows in the other.
  - An app shows up once it has opened some sound. If it plays on more than one output, the control changes all of them together.
  - The list starts closed, and Deckline remembers whether you left it open.

**Updating:** if you have 1.1.0 or later, open **Settings → General → Updates** and click **Update**.

### 1.4.0

**New**

- **Ultra-compact mode.** The bar gets much narrower: small icons with the number right below them. Brightness and volume show only the icon, and the number appears for a moment while you change it.
  - Pick it in **Settings → General → Bar size**: **Normal**, **Compact** or **Ultra-compact**. It applies to the horizontal bar.

**Improved**

- **New colors in the Colorful and Dracula themes.** Several icons had the same or very similar colors. Now each icon has its own, in light and dark modes. In Dracula, only the internet arrows repeat colors from other items.
- **The controller icon only shows while a controller is connected.** It used to stay on the bar all the time.
- **The charging symbol sits right next to the device icon**, instead of after the number.
- **New default layout for new installs:** ultra-compact, attached to the taskbar next to the Windows tray, with internet speed first. The microphone and the mouse and keyboard battery start off; turn them on in the settings. If you are updating, your bar stays the way you left it.

**Updating:** if you have 1.1.0 or later, open **Settings → General → Updates** and click **Update**.

### 1.3.0

**New**

- **Full right-click menu** (Windows 11). Right-clicking the desktop, files and folders opens the complete list right away, without going through **Show more options**. Turn it on in **Settings → Windows → Right-click menu**.
  - It starts off, and it is a setting of Windows itself, only for your user. File Explorer has to restart to apply it: Deckline shows a button for that, and it also applies after you restart the PC.
  - Turn it off in the same place to go back to the Windows 11 menu. Uninstalling Deckline also brings it back.

**Improved**

- **Deckline should show up sooner when the PC starts.** Attached to the taskbar, the bar could stay invisible while Windows was still loading. Now it no longer waits for the sound to respond, and waits less for File Explorer. The gain depends on the PC and on how many apps open at startup.

**Fixed**

- **The same controller showing up twice** when connected by cable and Bluetooth at the same time. Confirmed on the DualSense. The same protection was added for the DualShock 4, the DualSense Edge, 8BitDo controllers and generic controllers that report their own address, but it hasn't been tested on those yet.
- **Double-clicking the desktop** to hide or show the icons sometimes did nothing, mainly right after turning on the PC.

**Updating:** if you have 1.1.0 or later, open **Settings → General → Updates** and click **Update**.

### 1.2.0

**New**

- **Clock on the bar.** A clock that looks like the Windows one: time on top, date below, in the format set in Windows. Clicking it opens the Windows calendar and notifications; clicking again closes them, just like the Windows clock.
  - You choose what it shows: **Time and date**, **Time only** or **Date only**, with or without **seconds** (it starts the way your Windows clock is set).
  - Off by default: turn on **Clock** in the list of items in the settings.
- **Hide Windows icons in the tray** (Windows 11). Pick which ones to hide: the **clock and date**, the **hidden icons arrow**, **volume**, **network** and the **microphone in use** indicator. Hide one, several or all of them.
- **Room for Deckline in the tray** (Windows 11). Drag Deckline over the Windows tray and drop it: it sticks to the right end of the taskbar and the Windows icons move to its left, so nothing is covered. The **Show desktop** button stays in the corner, where it always is. The room adjusts by itself when Deckline changes size.
  - Both are in **Settings → Windows → Windows icons in the tray**.

**How the tray features work:** to hide icons and make room, Deckline places a small helper inside the Windows taskbar through Windows' own XAML diagnostics interface. Nothing is changed on disk. Closing Deckline, even if it crashes, brings every icon back to its place. The helper stays loaded in the taskbar until you restart the PC or sign out. On Windows 10 these two features don't appear and nothing is touched.

**Updating:** if you have 1.1.0, open **Settings → General → Updates** and click **Update**.

### 1.1.0

**New**

- **Scroll on the taskbar changes the volume or brightness.** The taskbar is split into three parts (left, center and right; on a side taskbar, top, middle and bottom), and you pick **Nothing**, **Volume** or **Brightness** for each one. For the whole taskbar, pick the same in all three.
  - Works on empty spots, right at the edge near the clock, and on Deckline items that don't use the wheel (CPU, GPU, RAM and internet).
  - App icons keep changing their own volume, and Windows' own volume icon is left alone, so the volume never changes twice.
  - Brightness changes on the monitor of the taskbar you scroll on. A small popup shows the new value.
  - Holding Shift, Ctrl or Alt lets the wheel through without changing anything.
  - Off by default: **Settings → Windows → Taskbar**.
- **Built-in updater.** Once a day Deckline checks GitHub for a new version and lets you know. One click on **Update** (Settings → General → Updates) and it downloads the new version, closes, replaces itself and opens again, keeping your settings.
  - Works with both the installed and the portable version, with no administrator prompt.
  - Downloads only from this repository and checks the file against the SHA-256 fingerprint GitHub publishes before replacing anything.
  - The daily check can be turned off. No information about you is sent.

**Improved**

- **Lower memory use.** Deckline now gives memory back to Windows after the per-app volume popup, tooltips and hiding for full-screen apps, plus every 10 minutes as a safety net. In our tests it stays around 12–20 MB in use most of the time, instead of up to about 70 MB.

**Note:** the updater arrives with this version. If you have 1.0.0, download 1.1.0 manually once; after that, updates take one click.

### 1.0.0

- First release: performance, batteries, sound, monitor brightness and input, taskbar mouse actions, desktop icons, keyboard shortcuts, themes, Portuguese and English, installer and portable version.

---

## Português

### 1.7.0

**Novidades**

- **Clima na barra.** Um item opcional com a temperatura e um ícone que acompanha o tempo atual: sol, nuvens, chuva, trovoada. Clique nele para ver a sensação térmica, a umidade, o vento e a previsão de hoje e dos próximos três dias, com chance de chuva, mínima e máxima.
  - Vem desativado. Ative em **Configurações → Barra → Clima** e busque a sua cidade. É possível usar °C ou °F.
  - Os dados são da [Open-Meteo.com](https://open-meteo.com/), um serviço gratuito que não exige cadastro. Com o clima ativado, o Deckline consulta o serviço a cada 30 minutos e envia apenas a cidade pesquisada e as coordenadas aproximadas dela. Com ele desativado, nada é consultado.
- **Os três tamanhos da barra no menu do botão direito.** Normal, compacto e ultracompacto agora aparecem lado a lado, com o atual em destaque. Antes, o menu alternava apenas entre dois deles.

**Melhorias**

- **Velocidade da internet alinhada com os outros itens.** O texto agora se alinha conforme a posição dele na barra, e o espaço vazio ao lado não aparece mais com a barra no lado esquerdo da barra de tarefas.

**Para atualizar:** quem tem a 1.1.0 ou mais nova abre **Configurações → Geral → Atualizações** e clica em **Atualizar**.

### 1.6.0

**Novidades**

- **Remover a seta dos atalhos.** Oculta a seta que o Windows exibe no canto dos ícones de atalho, na área de trabalho e nas pastas. O funcionamento dos atalhos não muda. Ative em **Configurações → Windows → Área de trabalho**.
  - Vem desativado. É um ajuste do próprio Windows e vale para todos os usuários do PC, por isso o Windows pede permissão de administrador.
  - O Explorador precisa ser reiniciado para aplicar: o Deckline mostra um botão para isso, e a mudança também é aplicada ao reiniciar o PC.
  - Desative no mesmo lugar para a seta voltar. Desinstalar o Deckline também a restaura, com a mesma permissão.

**Melhorias**

- **Textos mais claros em todo o programa**, em português e inglês. Algumas opções mudaram de nome, mas funcionam da mesma forma.

**Para atualizar:** quem tem a 1.1.0 ou mais nova abre **Configurações → Geral → Atualizações** e clica em **Atualizar**.

### 1.5.0

**Novidades**

- **Volume de cada programa no painel de som.** Ao lado da saída de som em uso agora há uma setinha. Clique nela para ver a lista de programas, cada um com volume, porcentagem e botão de mudo, sem abrir as configurações do Windows.
  - É o mesmo volume que o Windows usa: o que você muda em um lugar aparece no outro.
  - O programa aparece na lista depois que abre algum som. Se ele toca em mais de uma saída, o controle muda todas juntas.
  - A lista começa fechada, e o Deckline lembra se você a deixou aberta.

**Para atualizar:** quem tem a 1.1.0 ou mais nova abre **Configurações → Geral → Atualizações** e clica em **Atualizar**.

### 1.4.0

**Novidades**

- **Modo ultracompacto.** A barra fica bem mais estreita: ícones pequenos com o número logo embaixo. O brilho e o volume mostram só o ícone, e o número aparece por um instante enquanto você muda o valor.
  - Escolha em **Configurações → Geral → Tamanho da barra**: **Normal**, **Compacto** ou **Ultracompacto**. Vale para a barra deitada.

**Melhorias**

- **Cores novas nos temas Colorido e Drácula.** Vários ícones tinham cores iguais ou muito parecidas. Agora cada ícone tem a sua, nos modos claro e escuro. No Drácula, só as setas da internet repetem cores de outros itens.
- **O ícone do controle só aparece com um controle conectado.** Antes ele ficava na barra o tempo todo.
- **O símbolo de carga fica ao lado do ícone do aparelho**, e não mais depois do número.
- **Nova disposição padrão para quem instala agora:** ultracompacta, presa à barra de tarefas ao lado da bandeja do Windows, com a velocidade da internet primeiro. O microfone e a bateria do mouse e do teclado começam desligados; dá para ligar nas configurações. Quem está atualizando continua com a barra do jeito que deixou.

**Para atualizar:** quem tem a 1.1.0 ou mais nova abre **Configurações → Geral → Atualizações** e clica em **Atualizar**.

### 1.3.0

**Novidades**

- **Menu completo no botão direito** (Windows 11). Clicar com o botão direito na área de trabalho, em arquivos e em pastas abre a lista completa direto, sem passar por **Mostrar mais opções**. Ligue em **Configurações → Windows → Menu do botão direito**.
  - Vem desligado, e é um ajuste do próprio Windows, só para o seu usuário. O Explorador de Arquivos precisa reiniciar para valer: o Deckline mostra um botão para isso, e também vale depois de reiniciar o PC.
  - Para voltar ao menu do Windows 11, desligue no mesmo lugar. Desinstalar o Deckline também traz ele de volta.

**Melhorias**

- **O Deckline deve aparecer mais cedo quando o PC liga.** Anexada à barra de tarefas, a barra podia ficar invisível enquanto o Windows ainda carregava. Agora ela não espera mais o som responder, e espera menos pelo Explorador. O ganho depende do PC e de quantos programas abrem no início.

**Correções**

- **O mesmo controle aparecia duas vezes** quando estava ligado pelo cabo e pelo Bluetooth ao mesmo tempo. Confirmado no DualSense. A mesma proteção foi colocada para o DualShock 4, o DualSense Edge, os controles 8BitDo e os genéricos que informam o próprio endereço, mas ainda não foi testada neles.
- **O clique duplo na área de trabalho**, que esconde ou mostra os ícones, às vezes não fazia nada, principalmente logo depois de ligar o PC.

**Para atualizar:** quem tem a 1.1.0 ou mais nova abre **Configurações → Geral → Atualizações** e clica em **Atualizar**.

### 1.2.0

**Novidades**

- **Relógio na barra.** Um relógio igual ao do Windows: hora em cima, data embaixo, no formato escolhido no Windows. Clicar nele abre o calendário e as notificações do Windows; clicar de novo fecha, igual ao relógio do Windows.
  - Você escolhe o que ele mostra: **Hora e data**, **Só a hora** ou **Só a data**, com ou sem **segundos** (começa do jeito que o relógio do seu Windows está).
  - Vem desligado: ligue **Relógio** na lista de itens das configurações.
- **Esconder ícones do Windows na bandeja** (Windows 11). Escolha quais esconder: **relógio e data**, a **setinha dos ícones ocultos**, **volume**, **rede** e o aviso de **microfone em uso**. Esconda um, vários ou todos.
- **Espaço para o Deckline na bandeja** (Windows 11). Arraste o Deckline para cima da bandeja do Windows e solte: ele gruda na ponta direita da barra de tarefas e os ícones do Windows passam para o lado esquerdo dele, sem nada tapado. O botão **Mostrar a área de trabalho** continua no cantinho de sempre. O espaço se ajusta sozinho quando o Deckline muda de tamanho.
  - Os dois ficam em **Configurações → Windows → Ícones do Windows na bandeja**.

**Como os recursos da bandeja funcionam:** para esconder ícones e abrir espaço, o Deckline coloca uma pecinha dentro da barra de tarefas do Windows pela ferramenta oficial de inspeção de XAML do próprio Windows. Nada é alterado em disco. Fechar o Deckline, mesmo se ele travar, faz todos os ícones voltarem para o lugar. A pecinha fica carregada na barra de tarefas até você reiniciar o PC ou sair da conta. No Windows 10 esses dois recursos não aparecem e nada é mexido.

**Para atualizar:** quem tem a 1.1.0 abre **Configurações → Geral → Atualizações** e clica em **Atualizar**.

### 1.1.0

**Novidades**

- **Scroll na barra de tarefas muda o volume ou o brilho.** A barra de tarefas é dividida em três partes (esquerda, centro e direita; com a barra na lateral, em cima, no meio e embaixo), e você escolhe **Nada**, **Volume** ou **Brilho** para cada uma. Para a barra inteira, escolha o mesmo nas três.
  - Vale nos espaços vazios, bem na ponta perto do relógio e nos itens do Deckline que não usam o scroll (CPU, GPU, RAM e internet).
  - Os ícones dos programas continuam mudando o volume deles, e o ícone de volume do próprio Windows fica de fora, para o volume nunca mudar duas vezes.
  - O brilho muda no monitor da barra de tarefas onde você rolou. Um aviso pequeno mostra o valor novo.
  - Segurando Shift, Ctrl ou Alt, o scroll passa sem mudar nada.
  - Vem desligado: **Configurações → Windows → Barra de tarefas**.
- **Atualizador no próprio programa.** Uma vez por dia o Deckline confere no GitHub se tem versão nova e avisa. Um clique em **Atualizar** (Configurações → Geral → Atualizações) e ele baixa a versão nova, fecha, troca e abre de novo, mantendo as suas configurações.
  - Funciona na versão instalada e na portátil, sem pedir administrador.
  - Só baixa deste repositório e confere o arquivo pela impressão digital SHA-256 que o GitHub publica antes de trocar qualquer coisa.
  - A conferência diária pode ser desligada. Nenhuma informação sua é enviada.

**Melhorias**

- **Menos memória.** O Deckline agora devolve memória ao Windows depois do aviso de volume por programa, das dicas e de se esconder em tela cheia, e também a cada 10 minutos, por garantia. Nos nossos testes ele fica perto de 12 a 20 MB em uso quase o tempo todo, em vez de até uns 70 MB.

**Observação:** o atualizador chega nesta versão. Quem tem a 1.0.0 precisa baixar a 1.1.0 manualmente uma vez; depois disso, atualizar é um clique.

### 1.0.0

- Primeira versão: desempenho, baterias, som, brilho e entrada do monitor, ações do mouse na barra de tarefas, ícones da área de trabalho, atalhos de teclado, temas, português e inglês, instalador e versão portátil.
