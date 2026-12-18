// Demonstracao do Deckline: um PC generico, desenhado aqui, imitando a barra de verdade.
// Tudo e calculado a partir do numero do quadro, entao o video sai igual toda vez.
// Legendas: ingles em destaque, portugues embaixo.
import { AbsoluteFill, useCurrentFrame, interpolate, Easing } from 'remotion';
import { MouseSide } from './MouseSide';

export const FPS = 30;
export const FRAMES = 790;

// ---------- Cores do tema Padrao (as mesmas do Themes.cs) ----------
const T = {
  Bg: '#1E2126', Card: '#2A2E35', Fg: '#F1F3F5', Dim: '#A3ABB8', Line: 'rgba(255,255,255,0.15)', Hover: 'rgba(255,255,255,0.09)',
  Track: '#434954', Accent: '#E8EAED', OnAccent: '#16181C', Good: '#6CCB7F',
};

const FONT = '"Segoe UI Variable Text", "Segoe UI", sans-serif';
const GLYPH = '"Segoe Fluent Icons", "Segoe MDL2 Assets"';
const G = {
  cpu: '\uEEA1', ram: '\uEEA0', pad: '\uE7FC', headset: '\uE7F6', bolt: '\uE945', sun: '\uE706',
  speaker: '\uE7F5', monitor: '\uE7F4', mic: '\uE720', check: '\uE73E',
  folder: '\uE8B7', globe: '\uE774', music: '\uE8D6', chat: '\uE8BD', mail: '\uE715', search: '\uE721',
  wifi: '\uE701', vol: '\uE767', up: '\uE70E', down: '\uE70D',
};
const volGlyph = (v) => (v === 0 ? '\uE992' : v < 34 ? '\uE993' : v < 67 ? '\uE994' : '\uE995');

// ---------- Tempo ----------
const ease = Easing.inOut(Easing.cubic);
// Valor animado entre pontos [quadro, valor]
const kf = (f, pts) =>
  interpolate(f, pts.map((p) => p[0]), pts.map((p) => p[1]), { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: ease });
const fade = (f, a, b, d = 10) => kf(f, [[a - d, 0], [a, 1], [b, 1], [b + d, 0]]);
// Degraus: o valor muda "step" a cada "every" quadros, a partir de "start"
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

// Saidas de som, na ordem em que o scroll passa por elas
const OUTS = [
  { g: G.speaker, n: 'Speakers', pt: 'Caixa de som' },
  { g: G.monitor, n: 'Monitor', pt: 'Monitor' },
  { g: G.headset, n: 'Bluetooth headphones', pt: 'Fone Bluetooth' },
];

// ---------- Roteiro (quadros a 30 por segundo) ----------
const CAPTIONS = [
  [62, 150, 'Live performance', 'Desempenho em tempo real: CPU, GPU, RAM e rede'],
  [152, 230, 'Controller and headset battery', 'Bateria do controle e do fone'],
  [232, 378, 'Scroll to change the volume and switch devices', 'Role o scroll para mudar o volume e trocar de dispositivo'],
  [380, 518, 'Monitor brightness and input', 'Brilho e entrada do monitor'],
  [522, 640, 'Per-app volume, right from the taskbar', 'Volume de cada programa, direto na barra de tarefas'],
  [646, 718, 'Double-click the desktop to hide or show the icons', 'Clique duplo na área de trabalho esconde ou mostra os ícones'],
];

// Cursor: onde ele esta em cada momento
const VIDEOGAME_ROW = [1010, 598];
const CURSOR = [
  [0, [760, 420]], [232, [760, 420]], [250, [SEG.vol.cx, SEG_Y]], [290, [SEG.vol.cx, SEG_Y]],
  [298, [SEG.som.cx, SEG_Y]], [374, [SEG.som.cx, SEG_Y]],
  [386, [SEG.brilho.cx, SEG_Y]], [464, [SEG.brilho.cx, SEG_Y]], [474, [SEG.entrada.cx, SEG_Y]],
  [488, VIDEOGAME_ROW], [514, VIDEOGAME_ROW],
  [532, [APP_X(MUSIC), SEG_Y]], [636, [APP_X(MUSIC), SEG_Y]], [664, [1110, 540]], [FRAMES, [1110, 540]],
];
const CLICKS = [340, 476, 492, 672, 678, 700, 706];
// [inicio, fim, direcao]: -1 rola para cima (aumenta), 1 rola para baixo
const SCROLLS = [[254, 288, -1], [302, 326, 1], [390, 420, 1], [426, 462, -1], [540, 576, 1], [582, 612, -1]];
// Mouse em destaque: [inicio, fim, lado da tela]
const MOUSE = [[244, 332, 'left'], [382, 466, 'left'], [534, 618, 'right']];

// Camera: centro (x, y) e zoom
const CAMERA = [
  [0, [640, 360, 1]], [62, [640, 360, 1]], [92, [BAR_X + BAR_W / 2, 531, 1.9]],
  [152, [BAR_X + BAR_W / 2, 531, 1.9]], [168, [SEG.bateria.cx, 600, 2.6]], [218, [SEG.bateria.cx, 600, 2.6]],
  [236, [850, 488, 1.5]], [518, [850, 488, 1.5]], [536, [457, 463, 1.4]], [636, [457, 463, 1.4]],
  [656, [640, 360, 1]],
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

const Bar = ({ v }) => {
  const seg = (id, children) => (
    <div key={id} style={{ position: 'absolute', left: SEG[id].x - BAR_X, width: SEG[id].w, top: 0, height: TB, display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 6 }}>
      {children}
    </div>
  );
  const divs = [];
  SEGS.reduce((x, [id, w]) => {
    if (id === 'div') divs.push(<div key={x} style={{ position: 'absolute', left: x - BAR_X + 6, top: 14, width: 1, height: 20, background: T.Line }} />);
    return x + w;
  }, BAR_X);
  return (
    <div style={{ position: 'absolute', left: BAR_X, top: TBY, width: BAR_W, height: TB }}>
      {divs}
      {seg('cpu', [<Glyph key="i" g={G.cpu} color={T.Dim} />, <Text key="n" color={T.Fg}>{v.cpu}%</Text>])}
      {seg('gpu', [<GpuIcon key="i" color={T.Dim} />, <Text key="n" color={T.Fg}>{v.gpu}%</Text>])}
      {seg('ram', [<Glyph key="i" g={G.ram} color={T.Dim} />, <Text key="n" color={T.Fg}>{v.ram}%</Text>])}
      {seg('rede', (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 1 }}>
          <Text size={11} color={T.Fg}>↓ {v.down}</Text>
          <Text size={11} color={T.Fg}>↑ {v.up}</Text>
        </div>
      ))}
      {seg('bateria', [
        <Glyph key="p" g={G.pad} size={16} color={T.Dim} />, <Text key="pn" color={T.Fg}>{v.pad}%</Text>,
        <Glyph key="h" g={G.headset} size={16} color={T.Dim} style={{ marginLeft: 6 }} />, <Text key="hn" color={T.Fg}>{v.headset}%</Text>,
        <Glyph key="c" g={G.bolt} size={10} color={T.Good} style={{ marginLeft: -3 }} />,
      ])}
      {seg('brilho', [<Glyph key="i" g={G.sun} color={T.Dim} />, <Text key="n" color={T.Fg}>{v.bright}%</Text>])}
      {seg('vol', [<Glyph key="i" g={volGlyph(v.vol)} color={T.Dim} />, <Text key="n" color={T.Fg}>{v.vol}%</Text>])}
      {seg('som', <Glyph g={OUTS[v.dev].g} color={T.Dim} />)}
      {seg('mic', <Glyph g={G.mic} color={T.Dim} />)}
      {seg('entrada', <Glyph g={G.monitor} color={T.Dim} />)}
    </div>
  );
};

const Slider = ({ value, width }) => (
  <div style={{ position: 'relative', width, height: 16 }}>
    <div style={{ position: 'absolute', top: 6, left: 0, right: 0, height: 4, borderRadius: 2, background: T.Track }} />
    <div style={{ position: 'absolute', top: 6, left: 0, width: (width * value) / 100, height: 4, borderRadius: 2, background: T.Accent }} />
    <div style={{ position: 'absolute', top: 1, left: (width * value) / 100 - 7, width: 14, height: 14, borderRadius: 7, background: T.Accent }} />
  </div>
);

// Painel que sobe da barra de tarefas, como no Deckline
const Panel = ({ x, width, show, children }) => {
  const rise = (1 - show) * 14;
  return (
    <div style={{
      position: 'absolute', left: x, bottom: TB + 8 - rise, width, opacity: show, background: T.Bg, borderRadius: 8,
      border: `1px solid ${T.Line}`, boxShadow: '0 12px 32px rgba(0,0,0,0.45)', padding: '14px 14px 12px',
    }}>
      {children}
    </div>
  );
};

const AudioPanel = ({ show, dev, vols }) => {
  const Row = ({ o }) => (
    <div style={{ background: o.on ? T.Card : 'transparent', borderRadius: 6, padding: '8px 10px', marginBottom: 4 }}>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
        <Glyph g={o.g} color={T.Dim} />
        <Text color={T.Fg} weight={o.on ? 600 : 400}>{o.n}</Text>
        <div style={{ flex: 1 }} />
        {o.on && <Glyph g={G.check} size={13} color={T.Accent} />}
      </div>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginTop: 8 }}>
        <Glyph g={o.g === G.mic ? G.mic : volGlyph(o.v)} size={13} color={T.Dim} />
        <Slider value={o.v} width={180} />
        <Text size={11} color={T.Dim}>{o.v}%</Text>
      </div>
    </div>
  );
  return (
    <Panel x={SEG.som.cx - 200} width={300} show={show}>
      <Text size={14} weight={600} color={T.Fg} style={{ display: 'block', margin: '0 0 8px 2px' }}>Sound output</Text>
      {OUTS.map((o, i) => <Row key={o.n} o={{ g: o.g, n: o.n, v: vols[i], on: i === dev }} />)}
      <Text size={14} weight={600} color={T.Fg} style={{ display: 'block', margin: '10px 0 8px 2px' }}>Sound input</Text>
      <Row o={{ g: G.mic, n: 'USB microphone', v: 100, on: true }} />
    </Panel>
  );
};

// Aviso curto acima do item de som enquanto o scroll troca o dispositivo
const DeviceToast = ({ show, dev }) => (
  <div style={{ position: 'absolute', left: SEG.som.cx - 100, bottom: TB + 8, width: 200, opacity: show, display: 'flex', justifyContent: 'center' }}>
    <div style={{ display: 'flex', alignItems: 'center', gap: 8, background: T.Bg, border: `1px solid ${T.Line}`, borderRadius: 6, padding: '7px 12px', boxShadow: '0 8px 20px rgba(0,0,0,0.4)' }}>
      <Glyph g={OUTS[dev].g} size={14} color={T.Fg} />
      <Text color={T.Fg}>{OUTS[dev].n}</Text>
    </div>
  </div>
);

const MonitorPanel = ({ show, bright, consoleIn }) => {
  const inputs = [
    { n: 'DisplayPort · PC', on: !consoleIn },
    { n: 'HDMI 1 · Game console', on: consoleIn },
    { n: 'HDMI 2', on: false },
  ];
  return (
    <Panel x={SEG.entrada.cx - 230} width={290} show={show}>
      <Text size={14} weight={600} color={T.Fg} style={{ display: 'block', margin: '0 0 10px 2px' }}>Monitor</Text>
      <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
        <Glyph g={G.sun} color={T.Dim} />
        <Slider value={bright} width={196} />
        <Text size={11} color={T.Dim}>{bright}%</Text>
      </div>
      <Text size={12} color={T.Dim} style={{ display: 'block', margin: '12px 0 6px 2px' }}>Video input</Text>
      {inputs.map((i) => (
        <div key={i.n} style={{ display: 'flex', alignItems: 'center', background: T.Card, borderRadius: 6, padding: '8px 12px', marginBottom: 4 }}>
          <Text color={T.Fg}>{i.n}</Text>
          <div style={{ flex: 1 }} />
          <Text size={11} color={i.on ? T.Accent : T.Dim}>{i.on ? 'in use' : 'switch'}</Text>
        </div>
      ))}
    </Panel>
  );
};

// Onda de audio animada; a altura acompanha o volume do programa
const Wave = ({ f, level, bars, width, height }) => {
  const gap = 2, bw = (width - gap * (bars - 1)) / bars;
  return (
    <div style={{ display: 'flex', alignItems: 'center', gap, width, height }}>
      {Array.from({ length: bars }, (_, i) => {
        const e = 0.25 + 0.75 * Math.abs(Math.sin(i * 0.62 + f * 0.31) * Math.sin(i * 0.21 - f * 0.13 + 1.3));
        const h = Math.max(3, height * e * (level / 100));
        return <div key={i} style={{ width: bw, height: h, borderRadius: bw / 2, background: 'linear-gradient(180deg, #FF8FA8, #FF6B8B 50%, #C94BFF)', opacity: 0.55 + 0.45 * (level / 100) }} />;
      })}
    </div>
  );
};

// Janela do programa de musica, tocando na area de trabalho
const Player = ({ f, level, show }) => (
  <div style={{ opacity: show, transform: `scale(${0.94 + 0.06 * show})`, position: 'absolute', left: 340, top: 312, width: 300, height: 176, borderRadius: 10, background: 'rgba(30,24,36,0.96)', border: '1px solid rgba(255,255,255,0.1)', boxShadow: '0 20px 50px rgba(0,0,0,0.45)', overflow: 'hidden' }}>
    <div style={{ height: 30, display: 'flex', alignItems: 'center', gap: 8, padding: '0 12px', borderBottom: '1px solid rgba(255,255,255,0.06)' }}>
      <Glyph g={G.music} size={13} color="#FF6B8B" /><Text size={12} color="#DDD">Music</Text>
    </div>
    <div style={{ padding: '12px 16px 0' }}>
      <Text size={14} weight={600} color="#F5F0F7" style={{ display: 'block' }}>Night Drive</Text>
      <Text size={11} color="#B8A9C4" style={{ display: 'block', marginTop: 2 }}>Synthwave Mix</Text>
      <div style={{ marginTop: 6 }}><Wave f={f} level={level} bars={34} width={268} height={64} /></div>
      <div style={{ marginTop: 6, height: 3, borderRadius: 2, background: 'rgba(255,255,255,0.12)' }}>
        <div style={{ width: `${30 + (f / FRAMES) * 40}%`, height: 3, borderRadius: 2, background: '#FF6B8B' }} />
      </div>
    </div>
  </div>
);

// Aviso do brilho acima do item da barra
const BrightHud = ({ show, bright }) => (
  <div style={{ position: 'absolute', left: SEG.brilho.cx - 110, bottom: TB + 10 - (1 - show) * 10, width: 220, height: 44, opacity: show, borderRadius: 10, background: T.Bg, border: `1px solid ${T.Line}`, boxShadow: '0 10px 26px rgba(0,0,0,0.5)', display: 'flex', alignItems: 'center', gap: 12, padding: '0 14px' }}>
    <Glyph g={G.sun} size={18} color="#FFD166" />
    <div style={{ position: 'relative', flex: 1, height: 5, borderRadius: 3, background: T.Track }}>
      <div style={{ position: 'absolute', left: 0, top: 0, height: 5, borderRadius: 3, width: `${bright}%`, background: '#FFD166' }} />
    </div>
    <Text size={14} weight={600} color={T.Fg}>{bright}%</Text>
  </div>
);

// Volume de um programa: a miniatura do Windows e, acima dela, o aviso do Deckline
const AppVolume = ({ f, show, level }) => {
  const x = APP_X(MUSIC);
  return (
    <div style={{ opacity: show }}>
      <div style={{ position: 'absolute', left: x - 110, bottom: TB + 8, width: 220, height: 150, borderRadius: 8, background: 'rgba(40,40,44,0.96)', border: '1px solid rgba(255,255,255,0.12)', padding: 8 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          <Glyph g={G.music} size={13} color="#FF6B8B" />
          <Text size={12} color="#EEE">Music</Text>
        </div>
        <div style={{ marginTop: 8, height: 108, borderRadius: 4, background: 'linear-gradient(135deg,#3b1f2b,#1e2a44)', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
          <Wave f={f} level={level} bars={26} width={180} height={70} />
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
        <Text size={11} color="#EEE">2:32 PM</Text>
        <Text size={11} color="#EEE">12/18/2026</Text>
      </div>
    </div>
  </div>
);

const DESK = [['\uE7F8', 'This PC', '#4CC2FF'], ['\uE8B7', 'Projects', '#F7C948'], ['\uE8B7', 'Photos', '#F7C948'], ['\uE8A5', 'Notes.txt', '#E6E6E6'], ['\uE74D', 'Recycle Bin', '#C8CCD2']];
const DesktopIcons = ({ show }) => (
  <div style={{ position: 'absolute', left: 14, top: 14, opacity: show, transform: `scale(${0.92 + 0.08 * show})`, transformOrigin: '0 0' }}>
    {DESK.map(([g, n, c]) => (
      <div key={n} style={{ width: 76, height: 78, display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 6 }}>
        <Glyph g={g} size={30} color={c} />
        <Text size={11} color="#F1F3F5" style={{ textShadow: '0 1px 2px rgba(0,0,0,0.8)' }}>{n}</Text>
      </div>
    ))}
  </div>
);

const Wallpaper = ({ docs }) => (
  <AbsoluteFill style={{
    background: 'radial-gradient(ellipse at 30% 40%, #2f5fbf 0%, rgba(47,95,191,0) 55%), radial-gradient(ellipse at 75% 65%, #7a3fb8 0%, rgba(122,63,184,0) 50%), linear-gradient(160deg, #0d1630, #160d2b)',
  }}>
    <div style={{ opacity: docs, transform: `scale(${0.96 + 0.04 * docs})`, position: 'absolute', left: 430, top: 120, width: 520, height: 330, borderRadius: 10, background: 'rgba(32,33,38,0.85)', border: '1px solid rgba(255,255,255,0.08)', boxShadow: '0 20px 60px rgba(0,0,0,0.4)' }}>
      <div style={{ height: 34, borderBottom: '1px solid rgba(255,255,255,0.06)', display: 'flex', alignItems: 'center', padding: '0 14px', gap: 8 }}>
        <Glyph g={G.folder} size={14} color="#F7C948" /><Text size={12} color="#DDD">Documents</Text>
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
      <Glyph g={s[2] < 0 ? G.up : G.down} size={12} color="#fff" />
    </div>
  );
};

// ---------- Mouse em 3D com o dedo no scroll ----------
// A roda gira e o indicador empurra a cada "dente" do scroll, no sentido da rolagem
const MouseCloseUp = ({ f }) => {
  const m = MOUSE.find(([a, b]) => f >= a - 10 && f <= b + 10);
  if (!m) return null;
  const show = fade(f, m[0], m[1], 10);
  const s = SCROLLS.find(([a, b]) => f >= a && f <= b);
  const dir = s ? s[2] : 0;
  // Quanto a roda ja girou: anda so enquanto rola
  const turned = SCROLLS.reduce((acc, [a, b, d]) => acc + d * Math.max(0, Math.min(f, b) - a), 0);
  const notch = s ? ((f - s[0]) % 6) / 6 : 0;
  // Para baixo o dedo puxa e arqueia; para cima ele estica reto
  const pulse = Math.sin(notch * Math.PI);
  const curl = dir > 0 ? 0.5 + 0.5 * pulse : dir < 0 ? 0.12 * (1 - pulse) : 0.25;
  const left = m[2] === 'left' ? 50 : W - 50 - 300;

  return (
    <div style={{ position: 'absolute', left, top: 160, width: 300, height: 360, opacity: show, transform: `translateY(${(1 - show) * 20}px)` }}>
      <div style={{ position: 'absolute', inset: 0, borderRadius: 18, background: 'radial-gradient(ellipse at 50% 40%, rgba(40,44,54,0.95), rgba(14,16,20,0.92))', border: '1px solid rgba(255,255,255,0.12)', boxShadow: '0 20px 50px rgba(0,0,0,0.5)' }} />
      <div style={{ position: 'absolute', left: 0, top: 30, width: 300, height: 240 }}>
        <MouseSide width={300} height={240} turned={turned} curl={curl} />
      </div>
      {/* Seta do sentido da rolagem */}
      <div style={{ position: 'absolute', right: 18, top: 80, height: 90, width: 24, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'space-between' }}>
        <Glyph g={G.up} size={18} color={dir < 0 ? '#F1F3F5' : 'rgba(255,255,255,0.18)'} />
        <Glyph g={G.down} size={18} color={dir > 0 ? '#F1F3F5' : 'rgba(255,255,255,0.18)'} />
      </div>
      <div style={{ position: 'absolute', left: 0, right: 0, bottom: 20, textAlign: 'center' }}>
        <Text size={17} weight={600} color="#F1F3F5" style={{ display: 'block' }}>Just scroll</Text>
        <Text size={13} color="#A3ABB8" style={{ display: 'block', marginTop: 3 }}>É só rolar o scroll</Text>
      </div>
    </div>
  );
};

const Caption = ({ f }) => {
  const c = CAPTIONS.find(([a, b]) => f >= a - 10 && f <= b + 10);
  if (!c) return null;
  const o = fade(f, c[0], c[1]);
  return (
    <div style={{ position: 'absolute', top: 36, left: 0, right: 0, display: 'flex', justifyContent: 'center', opacity: o, transform: `translateY(${(1 - o) * -10}px)` }}>
      <div style={{ background: 'rgba(16,18,22,0.82)', border: '1px solid rgba(255,255,255,0.12)', borderRadius: 14, padding: '14px 28px', textAlign: 'center' }}>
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

// Texto que entra por partes (letras ou palavras): sobe, ganha nitidez e aparece
const outEase = Easing.out(Easing.cubic);
const Reveal = ({ f, start, text, by = 'word', step = 3, size, weight = 400, color, style }) => {
  const parts = by === 'char' ? [...text] : text.split(' ');
  return (
    <div style={{ display: 'flex', justifyContent: 'center', ...style }}>
      {parts.map((p, i) => {
        const t = interpolate(f, [start + i * step, start + i * step + 14], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: outEase });
        return (
          <span key={i} style={{ display: 'inline-block', opacity: t, transform: `translateY(${(1 - t) * 18}px)`, filter: `blur(${(1 - t) * 6}px)`, whiteSpace: 'pre' }}>
            <Text size={size} weight={weight} color={color} style={{ marginRight: by === 'word' && i < parts.length - 1 ? size * 0.28 : 0 }}>{p}</Text>
          </span>
        );
      })}
    </div>
  );
};

// Logo com as tres barras crescendo uma depois da outra
const AnimLogo = ({ f, start, size }) => {
  const g = (i) => interpolate(f, [start + i * 4, start + i * 4 + 14], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: Easing.out(Easing.back(1.6)) });
  const box = interpolate(f, [start - 6, start + 6], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: outEase });
  const bars = [[2.25, 6.25, 6.75, '#4CC2FF'], [7.25, 3.25, 9.75, '#F1F3F5'], [12.25, 8.5, 4.5, '#6CCB7F']];
  return (
    <svg width={size} height={size} viewBox="0 0 16 16" style={{ transform: `scale(${0.7 + 0.3 * box}) rotate(${(1 - box) * -12}deg)`, opacity: box }}>
      <rect x="0" y="0" width="16" height="16" rx="3.5" fill="#1E2126" />
      {bars.map(([x, y, h, c], i) => <rect key={i} x={x} y={13 - h * g(i)} width="2" height={h * g(i)} fill={c} />)}
    </svg>
  );
};

// Linha de luz que passa por baixo do titulo
const Sweep = ({ f, start, width }) => {
  const t = interpolate(f, [start, start + 24], [0, 1], { extrapolateLeft: 'clamp', extrapolateRight: 'clamp', easing: outEase });
  return <div style={{ width: width * t, height: 2, borderRadius: 1, background: 'linear-gradient(90deg, rgba(76,194,255,0), #4CC2FF, rgba(108,203,127,0))', opacity: 0.9 }} />;
};

const Card = ({ f, a, b, children }) => {
  const o = kf(f, [[a, a === 0 ? 1 : 0], [a + 12, 1], [b - 12, 1], [b, b >= FRAMES ? 1 : 0]]);
  return (
    <AbsoluteFill style={{ background: 'rgba(10,12,18,0.78)', backdropFilter: 'blur(6px)', opacity: o, alignItems: 'center', justifyContent: 'center', flexDirection: 'column', gap: 16 }}>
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

  // Som: o scroll sobe o volume da caixa e depois troca para o monitor e o fone
  const speakerVol = steps(f, 254, 6, 5, 30, 5);
  const dev = f < 306 ? 0 : f < 318 ? 1 : 2;
  const vols = [speakerVol, 100, 45];
  // Brilho: o scroll abaixa ate 20% e depois sobe ate 80%; a tela inteira acompanha
  const bright = f < 426 ? steps(f, 390, 6, 5, 70, -10) : steps(f, 426, 6, 6, 20, 10);
  const v = {
    cpu: Math.round(14 + spike + wave(1.7, 0, 5) + wave(0.6, 2, 3)),
    gpu: Math.round(7 + spike * 0.6 + wave(1.3, 1, 3)),
    ram: 43 + (f > 120 ? 1 : 0),
    down: ['1.2 MB/s', '860 KB/s', '2.4 MB/s', '1.7 MB/s', '640 KB/s'][q % 5],
    up: ['42 KB/s', '18 KB/s', '96 KB/s', '31 KB/s', '12 KB/s'][q % 5],
    pad: f < 190 ? 56 : 55,
    headset: 80 + Math.min(3, Math.max(0, Math.floor((f - 175) / 18))),
    bright, vol: vols[dev], dev,
  };

  const cx = at(f, CURSOR, 0), cy = at(f, CURSOR, 1);
  const camS = at(f, CAMERA, 2);
  // A camera nunca mostra fora da tela
  const camX = Math.min(W - W / 2 / camS, Math.max(W / 2 / camS, at(f, CAMERA, 0)));
  const camY = Math.min(H - H / 2 / camS, Math.max(H / 2 / camS, at(f, CAMERA, 1)));
  // Volume da musica: desce ate 20% e volta para 70%
  const appLevel = f < 582 ? steps(f, 540, 6, 6, 80, -10) : steps(f, 582, 6, 5, 20, 10);

  // Destaque em volta da bateria, na cena dela
  const glow = fade(f, 170, 216, 8);

  return (
    <AbsoluteFill style={{ background: '#000', overflow: 'hidden' }}>
      <div style={{ position: 'absolute', width: W, height: H, transformOrigin: '0 0', transform: `translate(${W / 2}px, ${H / 2}px) scale(${camS}) translate(${-camX}px, ${-camY}px)` }}>
        <div style={{ position: 'absolute', inset: 0, filter: `brightness(${(0.15 + 0.85 * bright / 70).toFixed(3)})` }}>
          <Wallpaper docs={kf(f, [[636, 1], [648, 0]])} />
          <DesktopIcons show={kf(f, [[680, 1], [688, 0], [706, 0], [714, 1]])} />
          <Player f={f} level={appLevel} show={kf(f, [[518, 0], [532, 1], [636, 1], [648, 0]])} />
        </div>
        <BrightHud show={kf(f, [[386, 0], [392, 1], [462, 1], [470, 0]])} bright={bright} />
        <Taskbar />
        <Bar v={v} />
        {glow > 0 && (
          <div style={{ position: 'absolute', left: SEG.bateria.x + 2, top: TBY + 7, width: SEG.bateria.w - 4, height: TB - 14, borderRadius: 6, border: `1.5px solid ${T.Accent}`, opacity: glow }} />
        )}
        <DeviceToast show={kf(f, [[302, 0], [306, 1], [332, 1], [338, 0]])} dev={dev} />
        <AudioPanel show={kf(f, [[340, 0], [348, 1], [366, 1], [374, 0]])} dev={dev} vols={vols} />
        <MonitorPanel show={kf(f, [[476, 0], [484, 1], [506, 1], [514, 0]])} bright={bright} consoleIn={f >= 493} />
        <AppVolume f={f} show={kf(f, [[534, 0], [540, 1], [630, 1], [638, 0]])} level={appLevel} />
        <ClickRing f={f} x={cx} y={cy} />
        <ScrollHint f={f} x={cx} y={cy} />
        <Cursor x={cx} y={cy} />
      </div>

      <Caption f={f} />
      <MouseCloseUp f={f} />

      {f < 70 && (
        <Card f={f} a={0} b={70}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 22 }}>
            <AnimLogo f={f} start={4} size={88} />
            <Reveal f={f} start={8} text="Deckline" by="char" step={2} size={76} weight={700} color="#F1F3F5" />
          </div>
          <Sweep f={f} start={20} width={420} />
          <Reveal f={f} start={26} text="Quick access to everyday PC controls" step={2} size={28} color="#E3E6EB" />
          <Reveal f={f} start={38} text="Acesso rápido aos controles do dia a dia no PC" step={1} size={20} color="#A3ABB8" />
        </Card>
      )}
      {f >= 722 && (
        <Card f={f} a={722} b={FRAMES}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 18 }}>
            <AnimLogo f={f} start={726} size={64} />
            <Reveal f={f} start={730} text="Deckline" by="char" step={2} size={56} weight={700} color="#F1F3F5" />
          </div>
          <Sweep f={f} start={740} width={340} />
          <Reveal f={f} start={744} text="Free and open source" step={3} size={24} color="#E3E6EB" />
          <Reveal f={f} start={750} text="Grátis e de código aberto" step={2} size={18} color="#A3ABB8" style={{ marginTop: -8 }} />
          <Reveal f={f} start={756} text="github.com/arturfeelix/deckline" by="char" step={0.6} size={20} color="#4CC2FF" style={{ marginTop: 6 }} />
          <Reveal f={f} start={766} text="🤖 Made with artificial intelligence · Feito com inteligência artificial" step={1} size={16} color="#A3ABB8" style={{ marginTop: 10 }} />
        </Card>
      )}
    </AbsoluteFill>
  );
};
