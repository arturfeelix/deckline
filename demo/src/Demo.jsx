// Demonstracao do Deckline: um PC generico, desenhado aqui, imitando a barra de verdade.
// Tudo e calculado a partir do numero do quadro, entao o video sai igual toda vez.
import { AbsoluteFill, useCurrentFrame, interpolate, Easing } from 'remotion';

export const FPS = 30;
export const FRAMES = 660;

// ---------- Cores (as mesmas do Themes.cs) ----------
const THEMES = {
  padrao: {
    Bg: '#1E2126', Card: '#2A2E35', Fg: '#F1F3F5', Dim: '#A3ABB8', Line: 'rgba(255,255,255,0.15)', Hover: 'rgba(255,255,255,0.09)',
    Track: '#434954', Accent: '#E8EAED', OnAccent: '#16181C', Good: '#6CCB7F',
    items: null,
  },
  colorido: {
    Bg: '#1E2126', Card: '#2A2E35', Fg: '#F1F3F5', Dim: '#A3ABB8', Line: 'rgba(255,255,255,0.15)', Hover: 'rgba(255,255,255,0.09)',
    Track: '#434954', Accent: '#4CC2FF', OnAccent: '#0B1A24', Good: '#6CCB7F',
    items: { Cpu: '#79B8FF', Gpu: '#85D99A', Ram: '#C3A6F5', Down: '#F2D06B', Up: '#F598B4', Pad: '#85D99A', Sun: '#EBCB74', Snd: '#79B8FF', Scr: '#C3A6F5' },
  },
  dracula: {
    Bg: '#282A36', Card: '#343746', Fg: '#F8F8F2', Dim: '#B4AFD6', Line: 'rgba(189,147,249,0.2)', Hover: 'rgba(189,147,249,0.13)',
    Track: '#4D5066', Accent: '#BD93F9', OnAccent: '#282A36', Good: '#50FA7B',
    items: { Cpu: '#BD93F9', Gpu: '#FF79C6', Ram: '#8BE9FD', Down: '#50FA7B', Up: '#F1FA8C', Pad: '#BD93F9', Sun: '#BD93F9', Snd: '#BD93F9', Scr: '#BD93F9' },
  },
};
const icon = (t, k) => (t.items ? t.items[k] : t.Dim);
const num = (t, k) => (t.items ? t.items[k] : t.Fg);

const FONT = '"Segoe UI Variable Text", "Segoe UI", sans-serif';
const GLYPH = '"Segoe Fluent Icons", "Segoe MDL2 Assets"';
const G = {
  cpu: '\uEEA1', ram: '\uEEA0', pad: '\uE7FC', headset: '\uE7F6', bolt: '\uE945', sun: '\uE706',
  speaker: '\uE7F5', monitor: '\uE7F4', mic: '\uE720', check: '\uE73E',
  folder: '\uE8B7', globe: '\uE774', music: '\uE8D6', chat: '\uE8BD', mail: '\uE715', search: '\uE721',
  wifi: '\uE701', vol: '\uE767', up: '\uE70E',
};
const volGlyph = (v) => (v === 0 ? '\uE992' : v < 34 ? '\uE993' : v < 67 ? '\uE994' : '\uE995');

// ---------- Tempo ----------
const ease = Easing.inOut(Easing.cubic);
// Valor animado entre pontos [quadro, valor]
const kf = (f, pts) =>
  interpolate(f, pts.map((p) => p[0]), pts.map((p) => p[1]), { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: ease });
const fade = (f, a, b, d = 10) => kf(f, [[a - d, 0], [a, 1], [b, 1], [b + d, 0]]);
// Degraus: o valor sobe "step" a cada "every" quadros, a partir de "start"
const steps = (f, start, every, count, from, step) => from + step * Math.max(0, Math.min(count, Math.floor((f - start) / every) + 1));

// ---------- Geometria da tela (1280 x 720) ----------
const W = 1280, H = 720, TB = 48, TBY = H - TB;
// Itens da barra no modo compacto, da esquerda para a direita; a largura fixa deixa o cursor achar cada um
const SEGS = [
  ['cpu', 58], ['gpu', 56], ['ram', 62], ['rede', 66], ['div', 13], ['bateria', 124], ['div', 13],
  ['brilho', 66], ['vol', 66], ['som', 32], ['mic', 32], ['entrada', 34],
];
const BAR_RIGHT = 1104;
const BAR_W = SEGS.reduce((s, x) => s + x[1], 0);
const BAR_X = BAR_RIGHT - BAR_W;
const SEG = {};
SEGS.reduce((x, [id, w]) => { if (id !== 'div') SEG[id] = { x, w, cx: x + w / 2 }; return x + w; }, BAR_X);
const SEG_Y = TBY + TB / 2;

// Icones do lado esquerdo da barra de tarefas
const APPS = [
  { g: 'start' }, { g: G.search, c: '#E6E6E6' }, { g: G.folder, c: '#F7C948' }, { g: G.globe, c: '#4CC2FF' },
  { g: G.music, c: '#FF6B8B' }, { g: G.chat, c: '#8C7CFF' }, { g: G.mail, c: '#4CC2FF' },
];
const APP_X = (i) => 14 + i * 44 + 20;
const MUSIC = 4;

// ---------- Roteiro (quadros a 30 por segundo) ----------
const CAPTIONS = [
  [62, 150, 'Desempenho em tempo real', 'Live performance: CPU, GPU, RAM and network'],
  [152, 230, 'Bateria do controle e do fone', 'Controller and headset battery'],
  [232, 350, 'Volume, saída de som e microfone', 'Volume, sound output and microphone'],
  [352, 448, 'Brilho e entrada do monitor', 'Monitor brightness and input'],
  [450, 524, 'Volume de cada programa, direto na barra de tarefas', 'Per-app volume, right from the taskbar'],
  [526, 600, 'Temas Padrão, Colorido e Drácula', 'Standard, Colorful and Dracula themes'],
];

// Cursor: onde ele esta em cada momento
const CURSOR = [
  [0, [760, 420]], [232, [760, 420]], [250, [SEG.vol.cx, SEG_Y]], [292, [SEG.vol.cx, SEG_Y]],
  [304, [SEG.som.cx, SEG_Y]], [324, [916, 459]], [348, [916, 459]],
  [362, [SEG.brilho.cx, SEG_Y]], [400, [SEG.brilho.cx, SEG_Y]], [412, [SEG.entrada.cx, SEG_Y]],
  [430, [1010, 598]], [450, [1010, 598]],
  [472, [APP_X(MUSIC), SEG_Y]], [520, [APP_X(MUSIC), SEG_Y]], [540, [1290, 260]], [660, [1290, 260]],
];
const CLICKS = [306, 326, 414, 432];
const SCROLLS = [[254, 288, -1], [366, 398, -1], [482, 512, 1]];

// Camera: centro (x, y) e zoom
const CAMERA = [
  [0, [640, 360, 1]], [62, [640, 360, 1]], [92, [BAR_X + BAR_W / 2, 531, 1.9]],
  [152, [BAR_X + BAR_W / 2, 531, 1.9]], [168, [SEG.bateria.cx, 600, 2.6]], [218, [SEG.bateria.cx, 600, 2.6]],
  [236, [850, 488, 1.5]], [448, [850, 488, 1.5]], [466, [360, 520, 1.8]], [520, [300, 520, 1.8]],
  [540, [BAR_X + BAR_W / 2, 525, 1.85]], [598, [BAR_X + BAR_W / 2, 525, 1.85]], [622, [640, 360, 1]],
];
const at = (f, table, i) => kf(f, table.map((p) => [p[0], p[1][i]]));

// ---------- Pecas ----------
const Glyph = ({ g, size = 15, color, style }) => (
  <span style={{ fontFamily: GLYPH, fontSize: size, color, lineHeight: 1, display: 'inline-block', ...style }}>{g}</span>
);

// A GPU no Deckline e desenhada (nao existe na fonte de icones)
const GpuIcon = ({ color }) => (
  <svg width="17" height="15" viewBox="0 0 17 15" fill="none" stroke={color} strokeWidth="1.1">
    <path d="M1 1.5h2v11" /><rect x="3" y="3.5" width="12.5" height="7.5" rx="0.8" /><circle cx="9.3" cy="7.2" r="2" />
    <path d="M5 11v2.2h6V11" />
  </svg>
);

const Text = ({ children, size = 13, color, weight = 400, style }) => (
  <span style={{ fontFamily: FONT, fontSize: size, color, fontWeight: weight, lineHeight: 1.15, whiteSpace: 'nowrap', ...style }}>{children}</span>
);

const Bar = ({ f, t, v }) => {
  const seg = (id, children) => (
    <div key={id} style={{ position: 'absolute', left: SEG[id].x - BAR_X, width: SEG[id].w, top: 0, height: TB, display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 6 }}>
      {children}
    </div>
  );
  const divs = [];
  SEGS.reduce((x, [id, w]) => {
    if (id === 'div') divs.push(<div key={x} style={{ position: 'absolute', left: x - BAR_X + 6, top: 14, width: 1, height: 20, background: t.Line }} />);
    return x + w;
  }, BAR_X);
  return (
    <div style={{ position: 'absolute', left: BAR_X, top: TBY, width: BAR_W, height: TB }}>
      {divs}
      {seg('cpu', [<Glyph key="i" g={G.cpu} color={icon(t, 'Cpu')} />, <Text key="n" color={num(t, 'Cpu')}>{v.cpu}%</Text>])}
      {seg('gpu', [<GpuIcon key="i" color={icon(t, 'Gpu')} />, <Text key="n" color={num(t, 'Gpu')}>{v.gpu}%</Text>])}
      {seg('ram', [<Glyph key="i" g={G.ram} color={icon(t, 'Ram')} />, <Text key="n" color={num(t, 'Ram')}>{v.ram}%</Text>])}
      {seg('rede', (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 1 }}>
          <Text size={11} color={t.items ? t.items.Down : t.Fg}>↓ {v.down}</Text>
          <Text size={11} color={t.items ? t.items.Up : t.Fg}>↑ {v.up}</Text>
        </div>
      ))}
      {seg('bateria', [
        <Glyph key="p" g={G.pad} size={16} color={icon(t, 'Pad')} />, <Text key="pn" color={t.Fg}>{v.pad}%</Text>,
        <Glyph key="h" g={G.headset} size={16} color={icon(t, 'Snd')} style={{ marginLeft: 6 }} />, <Text key="hn" color={t.Fg}>{v.headset}%</Text>,
        <Glyph key="c" g={G.bolt} size={10} color={t.Good} style={{ marginLeft: -3 }} />,
      ])}
      {seg('brilho', [<Glyph key="i" g={G.sun} color={icon(t, 'Sun')} />, <Text key="n" color={t.Fg}>{v.bright}%</Text>])}
      {seg('vol', [<Glyph key="i" g={volGlyph(v.vol)} color={icon(t, 'Snd')} />, <Text key="n" color={t.Fg}>{v.vol}%</Text>])}
      {seg('som', <Glyph g={v.headphones ? G.headset : G.speaker} color={icon(t, 'Snd')} />)}
      {seg('mic', <Glyph g={G.mic} color={icon(t, 'Snd')} />)}
      {seg('entrada', <Glyph g={G.monitor} color={icon(t, 'Scr')} />)}
    </div>
  );
};

const Slider = ({ t, value, width }) => (
  <div style={{ position: 'relative', width, height: 16 }}>
    <div style={{ position: 'absolute', top: 6, left: 0, right: 0, height: 4, borderRadius: 2, background: t.Track }} />
    <div style={{ position: 'absolute', top: 6, left: 0, width: (width * value) / 100, height: 4, borderRadius: 2, background: t.Accent }} />
    <div style={{ position: 'absolute', top: 1, left: (width * value) / 100 - 7, width: 14, height: 14, borderRadius: 7, background: t.Accent }} />
  </div>
);

// Painel que sobe da barra de tarefas, como no Deckline
const Panel = ({ t, x, width, show, children }) => {
  const rise = (1 - show) * 14;
  return (
    <div style={{
      position: 'absolute', left: x, bottom: TB + 8 - rise, width, opacity: show, background: t.Bg, borderRadius: 8,
      border: `1px solid ${t.Line}`, boxShadow: '0 12px 32px rgba(0,0,0,0.45)', padding: '14px 14px 12px',
    }}>
      {children}
    </div>
  );
};

const AudioPanel = ({ t, show, phones, vol, hoverPhones }) => {
  const outs = [
    { g: G.speaker, n: 'Caixa de som', v: phones ? 70 : vol, on: !phones },
    { g: G.headset, n: 'Fone Bluetooth', v: phones ? vol : 45, on: phones, hover: hoverPhones && !phones },
    { g: G.monitor, n: 'Monitor', v: 100, on: false },
  ];
  const Row = ({ o }) => (
    <div style={{ background: o.on ? t.Card : o.hover ? t.Hover : 'transparent', borderRadius: 6, padding: '8px 10px', marginBottom: 4 }}>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
        <Glyph g={o.g} color={t.Dim} />
        <Text color={t.Fg} weight={o.on ? 600 : 400}>{o.n}</Text>
        <div style={{ flex: 1 }} />
        {o.on && <Glyph g={G.check} size={13} color={t.Accent} />}
      </div>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginTop: 8 }}>
        <Glyph g={o.g === G.mic ? G.mic : volGlyph(o.v)} size={13} color={t.Dim} />
        <Slider t={t} value={o.v} width={180} />
        <Text size={11} color={t.Dim}>{o.v}%</Text>
      </div>
    </div>
  );
  return (
    <Panel t={t} x={SEG.som.cx - 200} width={300} show={show}>
      <Text size={14} weight={600} color={t.Fg} style={{ display: 'block', margin: '0 0 8px 2px' }}>Saída de som</Text>
      {outs.map((o) => <Row key={o.n} o={o} />)}
      <Text size={14} weight={600} color={t.Fg} style={{ display: 'block', margin: '10px 0 8px 2px' }}>Entrada de som</Text>
      <Row o={{ g: G.mic, n: 'Microfone USB', v: 100, on: true }} />
    </Panel>
  );
};

const MonitorPanel = ({ t, show, bright, console, hoverConsole }) => {
  const inputs = [
    { n: 'DisplayPort · PC', on: !console },
    { n: 'HDMI 1 · Videogame', on: console, hover: hoverConsole && !console },
    { n: 'HDMI 2', on: false },
  ];
  return (
    <Panel t={t} x={SEG.entrada.cx - 230} width={290} show={show}>
      <Text size={14} weight={600} color={t.Fg} style={{ display: 'block', margin: '0 0 10px 2px' }}>Monitor</Text>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
        <Glyph g={G.sun} color={icon(t, 'Sun')} />
        <Slider t={t} value={bright} width={196} />
        <Text size={11} color={t.Dim}>{bright}%</Text>
      </div>
      <Text size={12} color={t.Dim} style={{ display: 'block', margin: '12px 0 6px 2px' }}>Entrada de vídeo</Text>
      {inputs.map((i) => (
        <div key={i.n} style={{ display: 'flex', alignItems: 'center', background: i.hover ? t.Hover : t.Card, borderRadius: 6, padding: '8px 12px', marginBottom: 4 }}>
          <Text color={t.Fg}>{i.n}</Text>
          <div style={{ flex: 1 }} />
          <Text size={11} color={i.on ? t.Accent : t.Dim}>{i.on ? 'em uso' : 'trocar'}</Text>
        </div>
      ))}
    </Panel>
  );
};

// Volume de um programa: a miniatura do Windows e, acima dela, o aviso do Deckline
const AppVolume = ({ show, level }) => {
  const x = APP_X(MUSIC);
  return (
    <div style={{ opacity: show }}>
      <div style={{ position: 'absolute', left: x - 110, bottom: TB + 8, width: 220, height: 150, borderRadius: 8, background: 'rgba(40,40,44,0.96)', border: '1px solid rgba(255,255,255,0.12)', padding: 8 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <Glyph g={G.music} size={13} color="#FF6B8B" />
          <Text size={12} color="#EEE">Música</Text>
        </div>
        <div style={{ marginTop: 8, height: 108, borderRadius: 4, background: 'linear-gradient(135deg,#3b1f2b,#1e2a44)', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
          <Glyph g={G.music} size={40} color="rgba(255,255,255,0.5)" />
        </div>
      </div>
      <div style={{ position: 'absolute', left: x - 96, bottom: TB + 170, width: 192, height: 36, borderRadius: 8, background: '#1E2126', border: '1px solid rgba(255,255,255,0.15)', display: 'flex', alignItems: 'center', gap: 10, padding: '0 12px', boxShadow: '0 8px 20px rgba(0,0,0,0.4)' }}>
        <Glyph g={volGlyph(level)} size={14} color="#F1F3F5" />
        <div style={{ position: 'relative', flex: 1, height: 4, borderRadius: 2, background: '#434954' }}>
          <div style={{ position: 'absolute', left: 0, top: 0, height: 4, borderRadius: 2, width: `${level}%`, background: '#4CC2FF' }} />
        </div>
        <Text size={12} color="#F1F3F5">{level}%</Text>
      </div>
    </div>
  );
};

const Taskbar = () => (
  <div style={{ position: 'absolute', left: 0, top: TBY, width: W, height: TB, background: 'rgba(28,28,30,0.92)', borderTop: '1px solid rgba(255,255,255,0.08)' }}>
    {APPS.map((a, i) => (
      <div key={i} style={{ position: 'absolute', left: APP_X(i) - 20, top: 4, width: 40, height: 40, borderRadius: 6, display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
        {a.g === 'start' ? (
          <div style={{ display: 'grid', gridTemplateColumns: '9px 9px', gap: 2 }}>
            {[0, 1, 2, 3].map((k) => <div key={k} style={{ width: 9, height: 9, background: '#4CC2FF', borderRadius: 1 }} />)}
          </div>
        ) : <Glyph g={a.g} size={20} color={a.c} />}
        {i >= 2 && i <= 5 && <div style={{ position: 'absolute', bottom: 2, width: 6, height: 3, borderRadius: 2, background: '#9A9A9A' }} />}
      </div>
    ))}
    <div style={{ position: 'absolute', left: BAR_RIGHT + 10, top: 0, height: TB, display: 'flex', alignItems: 'center', gap: 12 }}>
      <Glyph g={G.up} size={11} color="#DDD" />
      <Glyph g={G.wifi} size={14} color="#EEE" />
      <Glyph g={G.vol} size={14} color="#EEE" />
      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', marginLeft: 4 }}>
        <Text size={11} color="#EEE">14:32</Text>
        <Text size={11} color="#EEE">18/12/2026</Text>
      </div>
    </div>
  </div>
);

const Wallpaper = () => (
  <AbsoluteFill style={{
    background: 'radial-gradient(ellipse at 30% 40%, #2f5fbf 0%, rgba(47,95,191,0) 55%), radial-gradient(ellipse at 75% 65%, #7a3fb8 0%, rgba(122,63,184,0) 50%), linear-gradient(160deg, #0d1630, #160d2b)',
  }}>
    <div style={{ position: 'absolute', left: 430, top: 120, width: 520, height: 330, borderRadius: 10, background: 'rgba(32,33,38,0.85)', border: '1px solid rgba(255,255,255,0.08)', boxShadow: '0 20px 60px rgba(0,0,0,0.4)' }}>
      <div style={{ height: 34, borderBottom: '1px solid rgba(255,255,255,0.06)', display: 'flex', alignItems: 'center', padding: '0 14px', gap: 8 }}>
        <Glyph g={G.folder} size={14} color="#F7C948" /><Text size={12} color="#DDD">Documentos</Text>
      </div>
      {[0, 1, 2, 3, 4, 5].map((r) => (
        <div key={r} style={{ display: 'flex', alignItems: 'center', gap: 10, padding: '10px 18px' }}>
          <div style={{ width: 16, height: 16, borderRadius: 3, background: 'rgba(255,255,255,0.15)' }} />
          <div style={{ width: 120 + ((r * 53) % 140), height: 8, borderRadius: 4, background: 'rgba(255,255,255,0.12)' }} />
        </div>
      ))}
    </div>
  </AbsoluteFill>
);

const Cursor = ({ x, y }) => (
  <svg style={{ position: 'absolute', left: x - 1, top: y - 1 }} width="16" height="24" viewBox="0 0 16 24">
    <path d="M1 1 L1 19 L5.5 14.8 L8.6 22 L11.4 20.8 L8.4 13.8 L14.5 13.8 Z" fill="#fff" stroke="#000" strokeWidth="1.2" strokeLinejoin="round" />
  </svg>
);

// Circulo que aparece no clique, e setas no scroll
const ClickRing = ({ f, x, y }) => {
  const c = CLICKS.find((k) => f >= k && f < k + 14);
  if (c === undefined) return null;
  const p = (f - c) / 14;
  return <div style={{ position: 'absolute', left: x - 4 - 14 * p, top: y - 4 - 14 * p, width: 8 + 28 * p, height: 8 + 28 * p, borderRadius: '50%', border: '2px solid rgba(255,255,255,0.9)', opacity: 1 - p }} />;
};
const ScrollHint = ({ f, x, y }) => {
  const s = SCROLLS.find(([a, b]) => f >= a && f <= b);
  if (!s) return null;
  const p = ((f - s[0]) % 8) / 8;
  return (
    <div style={{ position: 'absolute', left: x + 14, top: y - 22 + s[2] * 6 * p, opacity: 1 - p }}>
      <Glyph g={s[2] < 0 ? '\uE70E' : '\uE70D'} size={12} color="#fff" />
    </div>
  );
};

const Caption = ({ f }) => {
  const c = CAPTIONS.find(([a, b]) => f >= a - 10 && f <= b + 10);
  if (!c) return null;
  const o = fade(f, c[0], c[1]);
  return (
    <div style={{ position: 'absolute', top: 36, left: 0, right: 0, display: 'flex', justifyContent: 'center', opacity: o, transform: `translateY(${(1 - o) * -10}px)` }}>
      <div style={{ background: 'rgba(16,18,22,0.82)', border: '1px solid rgba(255,255,255,0.12)', borderRadius: 14, padding: '14px 28px', textAlign: 'center', backdropFilter: 'blur(8px)' }}>
        <Text size={30} weight={600} color="#F1F3F5" style={{ display: 'block' }}>{c[2]}</Text>
        <Text size={19} color="#A3ABB8" style={{ display: 'block', marginTop: 4 }}>{c[3]}</Text>
      </div>
    </div>
  );
};

const Logo = ({ size }) => (
  <svg width={size} height={size} viewBox="0 0 16 16">
    <rect x="0" y="0" width="16" height="16" rx="3.5" fill="#1E2126" />
    <rect x="2.25" y="6.25" width="2" height="6.75" fill="#4CC2FF" />
    <rect x="7.25" y="3.25" width="2" height="9.75" fill="#F1F3F5" />
    <rect x="12.25" y="8.5" width="2" height="4.5" fill="#6CCB7F" />
  </svg>
);

const Card = ({ f, a, b, children }) => {
  const o = kf(f, [[a, a === 0 ? 1 : 0], [a + 12, 1], [b - 12, 1], [b, b >= FRAMES ? 1 : 0]]);
  return (
    <AbsoluteFill style={{ background: 'rgba(10,12,18,0.78)', backdropFilter: 'blur(6px)', opacity: o, alignItems: 'center', justifyContent: 'center', flexDirection: 'column', gap: 18 }}>
      {children}
    </AbsoluteFill>
  );
};

// ---------- O video ----------
export const Demo = () => {
  const f = useCurrentFrame();

  // Os numeros mudam a cada meio segundo, como num programa de verdade
  const q = Math.floor(f / 15);
  const wave = (a, b, c) => Math.sin(q * a + b) * c;
  const spike = f > 105 && f < 140 ? 38 : 0;
  const theme = f < 545 ? 'padrao' : f < 572 ? 'colorido' : 'dracula';
  const t = THEMES[theme];

  const phones = f >= 327;
  const vol = phones ? 55 : steps(f, 254, 6, 5, 30, 5);
  const bright = steps(f, 366, 6, 5, 10, 10);
  const consoleIn = f >= 433;
  const v = {
    cpu: Math.round(14 + spike + wave(1.7, 0, 5) + wave(0.6, 2, 3)),
    gpu: Math.round(7 + spike * 0.6 + wave(1.3, 1, 3)),
    ram: 43 + (f > 120 ? 1 : 0),
    down: ['1,2 MB/s', '860 KB/s', '2,4 MB/s', '1,7 MB/s', '640 KB/s'][q % 5],
    up: ['42 KB/s', '18 KB/s', '96 KB/s', '31 KB/s', '12 KB/s'][q % 5],
    pad: f < 190 ? 56 : 55,
    headset: 80 + Math.min(3, Math.max(0, Math.floor((f - 175) / 18))),
    bright, vol, headphones: phones,
  };

  const cx = at(f, CURSOR, 0), cy = at(f, CURSOR, 1);
  const camS = at(f, CAMERA, 2);
  // A camera nunca mostra fora da tela
  const camX = Math.min(W - W / 2 / camS, Math.max(W / 2 / camS, at(f, CAMERA, 0)));
  const camY = Math.min(H - H / 2 / camS, Math.max(H / 2 / camS, at(f, CAMERA, 1)));
  const appLevel = steps(f, 482, 6, 5, 80, -8);

  // Destaque em volta da bateria, na cena dela
  const glow = fade(f, 170, 216, 8);

  return (
    <AbsoluteFill style={{ background: '#000', overflow: 'hidden' }}>
      <div style={{ position: 'absolute', width: W, height: H, transformOrigin: '0 0', transform: `translate(${W / 2}px, ${H / 2}px) scale(${camS}) translate(${-camX}px, ${-camY}px)` }}>
        <Wallpaper />
        <Taskbar />
        <Bar f={f} t={t} v={v} />
        {glow > 0 && (
          <div style={{ position: 'absolute', left: SEG.bateria.x + 2, top: TBY + 7, width: SEG.bateria.w - 4, height: TB - 14, borderRadius: 6, border: `1.5px solid ${t.Accent}`, opacity: glow }} />
        )}
        <AudioPanel t={t} show={kf(f, [[306, 0], [314, 1], [338, 1], [346, 0]])} phones={phones} vol={vol} hoverPhones={f >= 318} />
        <MonitorPanel t={t} show={kf(f, [[414, 0], [422, 1], [440, 1], [448, 0]])} bright={bright} console={consoleIn} hoverConsole={f >= 424} />
        <AppVolume show={kf(f, [[474, 0], [480, 1], [516, 1], [524, 0]])} level={appLevel} />
        <ClickRing f={f} x={cx} y={cy} />
        <ScrollHint f={f} x={cx} y={cy} />
        <Cursor x={cx} y={cy} />
      </div>

      <Caption f={f} />
      {f >= 545 && f < 600 && (
        <div style={{ position: 'absolute', top: 150, left: 0, right: 0, display: 'flex', justifyContent: 'center', gap: 12, opacity: fade(f, 547, 596, 8) }}>
          {[['padrao', 'Padrão'], ['colorido', 'Colorido'], ['dracula', 'Drácula']].map(([k, n]) => (
            <div key={k} style={{ padding: '8px 18px', borderRadius: 8, background: theme === k ? THEMES[k].Accent : 'rgba(30,33,38,0.85)', border: '1px solid rgba(255,255,255,0.15)' }}>
              <Text size={17} weight={600} color={theme === k ? THEMES[k].OnAccent : '#F1F3F5'}>{n}</Text>
            </div>
          ))}
        </div>
      )}

      {f < 70 && (
        <Card f={f} a={0} b={70}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 22, transform: `scale(${kf(f, [[0, 0.92], [40, 1]])})` }}>
            <Logo size={88} />
            <Text size={76} weight={700} color="#F1F3F5">Deckline</Text>
          </div>
          <Text size={26} color="#D7DBE2">Uma barra leve para o Windows</Text>
          <Text size={20} color="#A3ABB8">A light bar for Windows</Text>
        </Card>
      )}
      {f >= 600 && (
        <Card f={f} a={600} b={FRAMES}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 18 }}>
            <Logo size={64} />
            <Text size={56} weight={700} color="#F1F3F5">Deckline</Text>
          </div>
          <Text size={22} color="#D7DBE2">Grátis e de código aberto · Free and open source</Text>
          <Text size={20} color="#4CC2FF">github.com/arturfeelix/deckline</Text>
          <Text size={16} color="#A3ABB8" style={{ marginTop: 10 }}>🤖 Feito com inteligência artificial · Made with artificial intelligence</Text>
        </Card>
      )}
    </AbsoluteFill>
  );
};
