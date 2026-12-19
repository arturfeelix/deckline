# Changelog / Histórico de versões

**[English](#english) · [Português](#português)**

---

## English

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
