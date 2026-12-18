// Mouse visto de lado, desenho minimalista em cores solidas: a mao e um bloco so,
// e o indicador sai dela ate a roda. Rolando para baixo o dedo puxa e arqueia;
// rolando para cima ele estica reto sobre o mouse.
// "curl" vai de 0 (reto) a 1 (arqueado); "turned" e o quanto a roda ja girou.

const SKIN = '#E9AC8F';
const SKIN_DARK = '#D49479';
const K = [204, 80]; // onde o indicador sai da mao
const LEN = [54, 36, 28];
const STRAIGHT = [0.3, 0.2, 0.15]; // angulo de cada parte, apontando para a esquerda (positivo = para baixo)
const ARCHED = [-0.38, 0.62, 1.3];

const chain = (curl) => {
  let [x, y] = K;
  const pts = [[x, y]];
  let a = 0;
  for (let i = 0; i < 3; i++) {
    a = STRAIGHT[i] + (ARCHED[i] - STRAIGHT[i]) * curl;
    x -= Math.cos(a) * LEN[i];
    y += Math.sin(a) * LEN[i];
    pts.push([x, y]);
  }
  return { pts, a };
};

export const MouseSide = ({ width, height, curl, turned }) => {
  const { pts, a } = chain(curl);
  const finger = 'M' + pts.map((p) => p.join(' ')).join(' L');
  const tip = pts[3];
  const ridges = [];
  for (let i = 0; i < 12; i++) {
    const r = (i / 12) * Math.PI * 2 + turned * 0.09;
    const c = Math.cos(r), s = Math.sin(r);
    if (s > -0.1) ridges.push(<line key={i} x1={88 + c * 9} y1={120 - s * 9} x2={88 + c * 14} y2={120 - s * 14} stroke="#5B616C" strokeWidth="2.6" strokeLinecap="round" />);
  }
  return (
    <svg width={width} height={height} viewBox="0 0 300 240">
      {/* Sombra */}
      <ellipse cx="158" cy="200" rx="120" ry="7" fill="rgba(0,0,0,0.35)" />

      {/* Mouse: duas formas solidas, a de cima um pouco mais clara */}
      <path d="M40 194 C36 170, 46 140, 72 124 C102 104, 152 92, 192 96 C234 100, 268 128, 276 166 C279 184, 270 194, 256 194 Z" fill="#2B2F36" />
      <path d="M72 124 C102 104, 152 92, 192 96 C234 100, 268 128, 276 166 C250 140, 210 118, 160 114 C120 112, 92 118, 72 124 Z" fill="#3A3F48" />

      {/* Roda */}
      <circle cx="88" cy="120" r="15" fill="#111216" />
      {ridges}

      {/* Mao: um bloco so, com o indicador saindo dela */}
      <path d="M190 66 C220 54, 262 56, 300 62 L300 134 C268 128, 236 118, 214 106 C198 98, 186 88, 184 80 C183 74, 185 69, 190 66 Z" fill={SKIN} />
      <path d="M300 112 C270 110, 238 104, 214 96 L214 106 C236 118, 268 128, 300 134 Z" fill={SKIN_DARK} />
      <path d={finger} stroke={SKIN} strokeWidth="22" strokeLinecap="round" strokeLinejoin="round" fill="none" />
      {/* Unha */}
      <circle cx={tip[0] - Math.sin(a) * 6} cy={tip[1] - Math.cos(a) * 6} r="5" fill="#F7CDBA" />
    </svg>
  );
};
