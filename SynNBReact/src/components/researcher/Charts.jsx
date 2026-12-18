import { useState } from "react";
import { LEVELS, SERIES_COLORS, TEST_TYPES } from "./chartTheme.js";

// Araştırmacı paneli grafikleri: düz SVG, harici grafik kütüphanesi yok.
// Renkler test türüne sabit bağlıdır; filtre değişse de bir türün rengi değişmez.

const AXIS = "#cbd5e1";
const GRID = "#eef2f7";
const TEXT = "#334155";
const MUTED = "#64748b";

function fmt(value, digits = 1) {
  if (value === null || value === undefined || !Number.isFinite(Number(value))) return "—";
  return Number(value).toLocaleString("en-US", { maximumFractionDigits: digits });
}

// Ekseni temiz sayılara yuvarlar (0, 25, 50 …).
function niceScale(minValue, maxValue, ticks = 5) {
  const span = Math.max(maxValue - minValue, 1e-9);
  const rawStep = span / ticks;
  const magnitude = 10 ** Math.floor(Math.log10(rawStep));
  const step = [1, 2, 2.5, 5, 10].map((m) => m * magnitude).find((s) => s >= rawStep);
  const lo = Math.floor(minValue / step) * step;
  const hi = Math.ceil(maxValue / step) * step;
  const values = [];
  for (let v = lo; v <= hi + step / 2; v += step) values.push(Number(v.toFixed(6)));
  return { lo, hi, values };
}

// Üstü 4px yuvarlatılmış, tabanı düz sütun.
function columnPath(x, y, width, height) {
  const r = Math.min(4, width / 2, height);
  if (height <= 0) return "";
  return [
    `M${x},${y + height}`,
    `V${y + r}`,
    `Q${x},${y} ${x + r},${y}`,
    `H${x + width - r}`,
    `Q${x + width},${y} ${x + width},${y + r}`,
    `V${y + height}`,
    "Z",
  ].join(" ");
}

export function Legend({ items = TEST_TYPES }) {
  return (
    <div className="rp-legend" aria-label="Legend">
      {items.map((type) => (
        <span key={type} className="rp-legend-item">
          <span className="rp-legend-swatch" style={{ background: SERIES_COLORS[type] }} />
          {type}
        </span>
      ))}
    </div>
  );
}

function Tooltip({ tip }) {
  if (!tip) return null;
  return (
    <div className="rp-tooltip" style={{ left: tip.x, top: tip.y }} role="status">
      <strong>{tip.title}</strong>
      {tip.lines.map((line) => (
        <div key={line}>{line}</div>
      ))}
    </div>
  );
}

function YAxis({ scale, y, left, right, unit }) {
  return (
    <g>
      {scale.values.map((v) => (
        <g key={v}>
          <line x1={left} x2={right} y1={y(v)} y2={y(v)} stroke={GRID} />
          <text x={left - 8} y={y(v) + 4} textAnchor="end" fontSize="11" fill={MUTED}>
            {fmt(v, 0)}
            {unit === "%" ? "%" : ""}
          </text>
        </g>
      ))}
    </g>
  );
}

const WIDTH = 640;
const HEIGHT = 280;
const MARGIN = { top: 16, right: 16, bottom: 36, left: 52 };

// Seviyelere göre gruplanmış sütunlar: her test türünün ortalaması.
export function GroupedColumnChart({ rows, unit, valueLabel }) {
  const [tip, setTip] = useState(null);
  const values = rows.map((r) => r.mean).filter((v) => v !== null && v !== undefined);

  if (values.length === 0) {
    return <div className="rp-chart-empty">No data for this chart yet.</div>;
  }

  const maxValue = unit === "%" ? 100 : Math.max(...values) * 1.1;
  const scale = niceScale(0, maxValue);
  const plotW = WIDTH - MARGIN.left - MARGIN.right;
  const plotH = HEIGHT - MARGIN.top - MARGIN.bottom;
  const y = (v) => MARGIN.top + plotH - ((v - scale.lo) / (scale.hi - scale.lo)) * plotH;
  const groupW = plotW / LEVELS.length;
  const barW = Math.min(24, (groupW * 0.7) / TEST_TYPES.length - 2);
  const clusterW = TEST_TYPES.length * (barW + 2) - 2;

  return (
    <div className="rp-chart" onMouseLeave={() => setTip(null)}>
      <Legend />
      <svg viewBox={`0 0 ${WIDTH} ${HEIGHT}`} role="img" aria-label={`Mean ${valueLabel} by test type and N-Back level`}>
        <YAxis scale={scale} y={y} left={MARGIN.left} right={WIDTH - MARGIN.right} unit={unit} />
        {LEVELS.map((level, li) => {
          const x0 = MARGIN.left + li * groupW + (groupW - clusterW) / 2;
          return (
            <g key={level}>
              {TEST_TYPES.map((type, ti) => {
                const row = rows.find((r) => r.nBackLevel === level && r.testType === type);
                if (!row || row.mean === null || row.mean === undefined) return null;
                const x = x0 + ti * (barW + 2);
                const top = y(row.mean);
                const height = y(scale.lo) - top;
                const show = (event) => {
                  const box = event.currentTarget.ownerSVGElement.getBoundingClientRect();
                  setTip({
                    x: ((x + barW / 2) / WIDTH) * box.width,
                    y: (top / HEIGHT) * box.height,
                    title: `${type} · ${level}-Back`,
                    lines: [
                      `Mean: ${fmt(row.mean, 2)} ${unit}`,
                      `SD: ${fmt(row.stdDev, 2)}`,
                      `N: ${row.n}`,
                    ],
                  });
                };
                return (
                  <g key={type}>
                    <path d={columnPath(x, top, barW, height)} fill={SERIES_COLORS[type]} />
                    {/* Geniş hover alanı */}
                    <rect
                      x={x - 1}
                      y={MARGIN.top}
                      width={barW + 2}
                      height={plotH}
                      fill="transparent"
                      onMouseEnter={show}
                      onFocus={show}
                      tabIndex={0}
                      aria-label={`${type} ${level}-Back mean ${fmt(row.mean, 2)} ${unit}`}
                    />
                  </g>
                );
              })}
              <text x={MARGIN.left + li * groupW + groupW / 2} y={HEIGHT - 12} textAnchor="middle" fontSize="12" fill={TEXT}>
                {level}-Back
              </text>
            </g>
          );
        })}
        <line x1={MARGIN.left} x2={WIDTH - MARGIN.right} y1={y(scale.lo)} y2={y(scale.lo)} stroke={AXIS} />
      </svg>
      <Tooltip tip={tip} />
    </div>
  );
}

// N-Back seviyesine göre değişim: her test türü bir çizgi.
export function LevelLineChart({ rows, unit, valueLabel }) {
  const [tip, setTip] = useState(null);
  const values = rows.map((r) => r.mean).filter((v) => v !== null && v !== undefined);

  if (values.length === 0) {
    return <div className="rp-chart-empty">No data for this chart yet.</div>;
  }

  const lo = unit === "%" ? Math.min(...values) - 5 : Math.min(...values) * 0.9;
  const hi = unit === "%" ? Math.min(100, Math.max(...values) + 5) : Math.max(...values) * 1.1;
  const scale = niceScale(Math.max(0, lo), hi);
  const plotW = WIDTH - MARGIN.left - MARGIN.right;
  const plotH = HEIGHT - MARGIN.top - MARGIN.bottom;
  const x = (level) => MARGIN.left + ((level - 1) / 2) * (plotW - 80) + 40;
  const y = (v) => MARGIN.top + plotH - ((v - scale.lo) / (scale.hi - scale.lo)) * plotH;

  const showLevel = (level, event) => {
    const box = event.currentTarget.ownerSVGElement.getBoundingClientRect();
    setTip({
      x: (x(level) / WIDTH) * box.width,
      y: (MARGIN.top / HEIGHT) * box.height,
      title: `${level}-Back`,
      lines: TEST_TYPES.map((type) => {
        const row = rows.find((r) => r.nBackLevel === level && r.testType === type);
        return `${type}: ${fmt(row?.mean, 2)} ${unit} (N ${row?.n ?? 0})`;
      }),
    });
  };

  return (
    <div className="rp-chart" onMouseLeave={() => setTip(null)}>
      <Legend />
      <svg viewBox={`0 0 ${WIDTH} ${HEIGHT}`} role="img" aria-label={`Mean ${valueLabel} across N-Back levels`}>
        <YAxis scale={scale} y={y} left={MARGIN.left} right={WIDTH - MARGIN.right} unit={unit} />
        {tip && LEVELS.map((level) =>
          tip.title === `${level}-Back` ? (
            <line key={level} x1={x(level)} x2={x(level)} y1={MARGIN.top} y2={MARGIN.top + plotH} stroke={AXIS} />
          ) : null
        )}
        {TEST_TYPES.map((type) => {
          const points = LEVELS
            .map((level) => rows.find((r) => r.nBackLevel === level && r.testType === type))
            .filter((r) => r && r.mean !== null && r.mean !== undefined);
          if (points.length === 0) return null;
          return (
            <g key={type}>
              <polyline
                points={points.map((r) => `${x(r.nBackLevel)},${y(r.mean)}`).join(" ")}
                fill="none"
                stroke={SERIES_COLORS[type]}
                strokeWidth="2"
                strokeLinejoin="round"
                strokeLinecap="round"
              />
              {points.map((r) => (
                <circle
                  key={r.nBackLevel}
                  cx={x(r.nBackLevel)}
                  cy={y(r.mean)}
                  r="4.5"
                  fill={SERIES_COLORS[type]}
                  stroke="#ffffff"
                  strokeWidth="2"
                />
              ))}
            </g>
          );
        })}
        {LEVELS.map((level) => (
          <g key={level}>
            <text x={x(level)} y={HEIGHT - 12} textAnchor="middle" fontSize="12" fill={TEXT}>
              {level}-Back
            </text>
            <rect
              x={x(level) - 40}
              y={MARGIN.top}
              width="80"
              height={plotH}
              fill="transparent"
              tabIndex={0}
              onMouseEnter={(e) => showLevel(level, e)}
              onFocus={(e) => showLevel(level, e)}
              aria-label={`${level}-Back values`}
            />
          </g>
        ))}
      </svg>
      <Tooltip tip={tip} />
    </div>
  );
}

// Kutu grafiği: çeyrekler ve bıyıklar API'den hazır gelir.
export function BoxPlotChart({ boxes, unit, valueLabel }) {
  const [tip, setTip] = useState(null);
  const filled = boxes.filter((b) => b.n > 0);

  if (filled.length === 0) {
    return <div className="rp-chart-empty">No data for this chart yet.</div>;
  }

  const all = filled.flatMap((b) => [b.min, b.max]);
  const lo = unit === "%" ? Math.max(0, Math.min(...all) - 5) : Math.min(...all) * 0.9;
  const hi = unit === "%" ? Math.min(100, Math.max(...all) + 5) : Math.max(...all) * 1.05;
  const scale = niceScale(lo, hi);
  const plotW = WIDTH - MARGIN.left - MARGIN.right;
  const plotH = HEIGHT - MARGIN.top - MARGIN.bottom;
  const y = (v) => MARGIN.top + plotH - ((v - scale.lo) / (scale.hi - scale.lo)) * plotH;
  const groupW = plotW / LEVELS.length;
  const boxW = 22;
  const gap = 12;
  const clusterW = TEST_TYPES.length * boxW + (TEST_TYPES.length - 1) * gap;

  return (
    <div className="rp-chart" onMouseLeave={() => setTip(null)}>
      <Legend />
      <svg viewBox={`0 0 ${WIDTH} ${HEIGHT}`} role="img" aria-label={`Distribution of ${valueLabel} per participant`}>
        <YAxis scale={scale} y={y} left={MARGIN.left} right={WIDTH - MARGIN.right} unit={unit} />
        {LEVELS.map((level, li) => {
          const x0 = MARGIN.left + li * groupW + (groupW - clusterW) / 2;
          return (
            <g key={level}>
              {TEST_TYPES.map((type, ti) => {
                const b = boxes.find((r) => r.nBackLevel === level && r.testType === type);
                if (!b || b.n === 0) return null;
                const x = x0 + ti * (boxW + gap);
                const cx = x + boxW / 2;
                const color = SERIES_COLORS[type];
                const show = (event) => {
                  const box = event.currentTarget.ownerSVGElement.getBoundingClientRect();
                  setTip({
                    x: (cx / WIDTH) * box.width,
                    y: (y(b.whiskerHigh) / HEIGHT) * box.height,
                    title: `${type} · ${level}-Back (N ${b.n})`,
                    lines: [
                      `Median: ${fmt(b.median, 2)} ${unit}`,
                      `Q1–Q3: ${fmt(b.q1, 2)} – ${fmt(b.q3, 2)}`,
                      `Min–Max: ${fmt(b.min, 2)} – ${fmt(b.max, 2)}`,
                      `Outliers: ${b.outliers.length}`,
                    ],
                  });
                };
                return (
                  <g key={type}>
                    <line x1={cx} x2={cx} y1={y(b.whiskerHigh)} y2={y(b.q3)} stroke={color} strokeWidth="2" />
                    <line x1={cx} x2={cx} y1={y(b.q1)} y2={y(b.whiskerLow)} stroke={color} strokeWidth="2" />
                    <line x1={cx - 6} x2={cx + 6} y1={y(b.whiskerHigh)} y2={y(b.whiskerHigh)} stroke={color} strokeWidth="2" />
                    <line x1={cx - 6} x2={cx + 6} y1={y(b.whiskerLow)} y2={y(b.whiskerLow)} stroke={color} strokeWidth="2" />
                    <rect
                      x={x}
                      y={y(b.q3)}
                      width={boxW}
                      height={Math.max(2, y(b.q1) - y(b.q3))}
                      rx="4"
                      fill={color}
                      fillOpacity="0.18"
                      stroke={color}
                      strokeWidth="2"
                    />
                    <line x1={x} x2={x + boxW} y1={y(b.median)} y2={y(b.median)} stroke={TEXT} strokeWidth="2" />
                    {b.outliers.map((o, oi) => (
                      <circle key={oi} cx={cx} cy={y(o)} r="4" fill={color} stroke="#ffffff" strokeWidth="2" />
                    ))}
                    <rect
                      x={x - gap / 2}
                      y={MARGIN.top}
                      width={boxW + gap}
                      height={plotH}
                      fill="transparent"
                      tabIndex={0}
                      onMouseEnter={show}
                      onFocus={show}
                      aria-label={`${type} ${level}-Back median ${fmt(b.median, 2)}`}
                    />
                  </g>
                );
              })}
              <text x={MARGIN.left + li * groupW + groupW / 2} y={HEIGHT - 12} textAnchor="middle" fontSize="12" fill={TEXT}>
                {level}-Back
              </text>
            </g>
          );
        })}
      </svg>
      <Tooltip tip={tip} />
    </div>
  );
}
