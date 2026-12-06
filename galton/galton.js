// Galton-Brett – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of GaltonBridge (unity-simulations/Assets/Galton/Scripts) and
// reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, switchButton, chip, iconButton, button, soundButton, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });

// Tempo in 1-2-5 steps: slow motion to follow one ball from pin to pin, Zeitraffer for the pile. The controller's own
// factor, not Unity's time scale.
const TEMPI = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10];
const tempoText = (v) => `${num(v, v < 0.1 ? 2 : v < 1 ? 1 : 0)} ×`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  curve:  { color: "var(--paper)", name: "Verteilung", title: "Die Binomialverteilung auf dem Glas, gestrichelt die Gaußkurve" },
  path:   { color: "var(--red)", name: "Ein Weg", title: "Eine rote Kugel, ihr Weg und ihre Entscheidungen" },
  pascal: { color: "var(--cone-precession)", name: "Wege", title: "Die Zahl der Wege zu jedem Nagel: das Pascalsche Dreieck" },
  stats:  { color: "var(--red)", name: "Mittelwert und σ", title: "Gemessener Mittelwert mit Standardabweichung (rot), erwarteter (grau)" },
  errors: { color: "var(--cone-nutation)", name: "Streuung", title: "Wie weit die Zahl in einem Fach um die Erwartung streut" },
  counts: { color: "var(--cone-precession)", name: "Zählung", title: "Die Zahl der Kugeln über jedem Fach" },
};
const ALL_OFF = Object.fromEntries(Object.keys(HELPERS).map((k) => [k, false]));


// ---- the stage button: one close view per tab, of what matters there (Carlo, 2026-12-06: one button whose target
// follows the tab, not a button per view) ----

const DETAILS = {
  pins: "Nägel heranholen",                     // the top rows: decisions, the red ball's path, Pascal's numbers
  bins: "Fächer heranholen",                    // the pile against the curve, mean and σ underneath
  rail: "Perlen heranholen",                    // the sample tab's rail with the means
};


// ---- scenarios ----
// preset: the complete start state; tempo: the Tempo the tab starts with; controls: its sliders; helpers: the chips
// that can show something there; show: which are on; detail: the stage button's close view; text: what to look at,
// one thing to try.

const SCENARIOS = [
  {
    id: "board",
    title: "Galton-Brett",
    preset: { rows: 16, p: 0.5, balls: 1800, rate: 30 },
    tempo: 1,
    controls: ["balls", "rate"],
    helpers: ["curve", "path", "pascal", "stats", "errors", "counts"],
    show: { curve: true, path: true },
    detail: "pins",
    text: `
      <h2>Zufall und Gesetz</h2>
      <p>Jede Kugel trifft in jeder Reihe auf einen Nagel und springt nach links oder nach rechts, beides gleich
      wahrscheinlich. In welchem Fach sie landet, hängt nur davon ab, wie oft sie nach rechts gesprungen ist: bei 16
      Reihen null- bis sechzehnmal. Wohin die rote Kugel fällt, kann niemand vorhersagen. Doch die Fächer füllen sich
      jedes Mal zur selben Glocke.</p>
      <p>Die Linien auf dem Glas zeigen die Binomialverteilung: wie hoch jedes Fach am Ende stehen sollte. Gestrichelt
      ihre Näherung, die Gaußsche Glockenkurve.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Das Tempo auf 0,05 stellen und „Eine Kugel“ fallen
      lassen: Am Rand steht, wie die rote Kugel an jedem Nagel entschieden hat. Mit „Streuung“ sehen Sie, wie weit ein
      Fach von der Linie abweichen darf.</p>`,
  },
  {
    id: "rows",
    title: "Reihen",
    preset: { rows: 8, p: 0.5, balls: 500, rate: 20 },
    tempo: 1,
    controls: ["rows", "balls", "rate"],
    helpers: ["curve", "path", "pascal", "stats", "errors", "counts"],
    show: { pascal: true, curve: true },
    detail: "pins",
    text: `
      <h2>Viele Wege führen in die Mitte</h2>
      <p>Die Zahl an jedem Nagel gibt an, auf wie vielen Wegen eine Kugel ihn erreichen kann: Sie ist die Summe der
      beiden Zahlen darüber. So entsteht das Pascalsche Dreieck. Ein Fach in der Mitte erreicht man auf viel mehr Wegen
      als eines am Rand; da jeder Weg gleich wahrscheinlich ist, landen dort die meisten Kugeln. Die Zahl der Wege zum
      Fach <i>k</i> ist der Binomialkoeffizient.</p>
      <p>Mit mehr Reihen wird die Verteilung breiter, aber langsamer als das Brett: Ihre Standardabweichung wächst mit
      der Wurzel der Reihenzahl, <span class="formula"><i>σ</i> = √<i>n</i>&#8239;/&#8239;2</span>.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Reihen von 8 auf 32 vervierfachen: Die Glocke
      wird nur doppelt so breit.</p>`,
  },
  {
    id: "bias",
    title: "Schief",
    preset: { rows: 16, p: 0.3, balls: 1500, rate: 30 },
    tempo: 2,
    controls: ["p", "balls", "rate"],
    helpers: ["curve", "path", "stats", "errors", "counts"],
    show: { curve: true, stats: true },
    detail: "bins",
    text: `
      <h2>Wenn rechts wahrscheinlicher ist</h2>
      <p>Hier springt jede Kugel an jedem Nagel mit der Wahrscheinlichkeit <i>p</i> nach rechts – eine Einstellung des
      Modells, die kein echtes Brett auf Knopfdruck hat. Die Verteilung rückt zum Mittelwert
      <span class="formula"><i>n</i>&#8239;<i>p</i></span> und wird schmaler:
      <span class="formula"><i>σ</i> = √<i>n</i>&#8239;<i>p</i>&#8239;(1 − <i>p</i>)</span>.</p>
      <p>Unter den Fächern steht rot der gemessene Mittelwert mit der Standardabweichung, grau der erwartete.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span><i>p</i> = 0,1: Die Verteilung drängt sich an den
      linken Rand und wird schief – die Gaußkurve passt dann nicht mehr gut.</p>`,
  },
  {
    id: "sample",
    title: "Stichprobe",
    preset: { rows: 16, p: 0.5, samples: true, sampleSize: 20, rate: 60 },
    tempo: 2,
    controls: ["sampleSize", "rate"],
    helpers: ["curve", "path", "stats", "counts"],
    show: { curve: true, stats: true },
    sample: true,
    detail: "rail",
    text: `
      <h2>Warum man mehrmals misst</h2>
      <p>Jetzt fallen nur 20 Kugeln, dann öffnet sich der Boden der Fächer. So wenige Kugeln treffen die Kurve schlecht,
      und ihr Mittelwert liegt mal links, mal rechts von der Mitte. Jeder Mittelwert wird als Perle auf die Leiste unten
      gelegt. Die Leiste ist eine Lupe: Ihre Skala ist viermal gedehnt.</p>
      <p>Die Perlen sammeln sich viel enger als die Kugeln: Der Mittelwert aus <i>N</i> Kugeln streut nur um
      <span class="formula"><i>σ</i>&#8239;/&#8239;√<i>N</i></span>, den Fehler des Mittelwerts. Deshalb wiederholt man
      eine Messung und gibt den Mittelwert an.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Stichprobe von 20 auf 80 Kugeln vergrößern: Bei
      viermal so vielen Kugeln streuen die Perlen nur halb so weit.</p>`,
  },
  {
    id: "collisions",
    title: "Echte Stöße",
    preset: { rows: 32, p: 0.5, balls: 1500, rate: 30, model: "collisions" },
    tempo: 2,
    controls: ["tilt", "rows", "balls", "rate"],
    helpers: ["curve", "path", "stats", "counts"],
    show: { curve: true },
    detail: "bins",
    text: `
      <h2>Ein echtes Brett</h2>
      <p>Bisher war jeder Nagel ein Münzwurf. Hier stoßen die Kugeln wirklich: Sie prallen von den runden Nägeln ab,
      verlieren dabei Schwung, reiben und drehen sich. Wohin sie fallen, folgt allein aus der Mechanik und aus winzigen
      Unterschieden beim Start.</p>
      <p>Wieder entsteht eine Glocke – aber mehr als doppelt so breit wie die Binomialverteilung auf dem Glas. Eine
      echte Kugel vergisst ihren Schwung nicht: Sie überspringt Nägel und rollt eine Weile in dieselbe Richtung. Der
      Münzwurf an jedem Nagel ist eine Idealisierung.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Das Brett um 1° neigen: Die Verteilung rutscht um
      mehrere Fächer zur Seite.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[0];
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;                                       // the master switch over the chips
let paused = false;
let gate = true;
let tempoIndex = TEMPI.indexOf(1);
let closeView = false;
let maxBalls = 3000;
let ballsSlider = null;

const block = document.getElementById("sim");
const stage = document.getElementById("stage");
const tabs = document.getElementById("scenarios");
const toolbar = document.getElementById("toolbar");
const panel = document.getElementById("panel");
const hud = document.getElementById("hud");
const textBox = document.getElementById("scenario-text");
const notice = document.getElementById("notice");
const fullscreenButton = document.getElementById("fullscreen");
const closeButton = document.getElementById("close-view");

const flags = () => (helpersOn ? { ...ALL_OFF, ...show } : ALL_OFF);
const sendHelpers = () => sim.send("SetHelpers", flags());


function applyScenario(next) {
  scenario = next;
  values = { rows: 16, p: 0.5, balls: 1800, rate: 30, samples: false, sampleSize: 20, model: "bernoulli", tilt: 0, ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  setTempo(TEMPI.indexOf(next.tempo), false);
  setGate(true);
  setCloseView(false, false);
  sim.send("ApplyPreset", { ...values, gate: true, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  dropButton.replaceChildren(next.sample ? "Eine Stichprobe" : "Eine Kugel");
  dropButton.title = next.sample ? "Eine Stichprobe fallen lassen" : "Eine einzelne Kugel fallen lassen";
  buildHud();
  renderPanel();
}


// ---- tabs, toolbar, stage tools (built once) ----

tabs.append(...SCENARIOS.map((s) => el("button", {
  type: "button", class: "tab", role: "tab", "data-id": s.id, "aria-selected": "false", "aria-controls": "scenario-text",
  onclick: () => { if (s !== scenario) applyScenario(s); },
}, s.title)));

const pauseButton = iconButton({ icon: "pause", label: "Pause", onClick: () => {
  paused = !paused;
  sim.send("SetPaused", paused);
  pauseButton.setIcon(paused ? "play" : "pause", paused ? "Weiter" : "Pause");
}});
// Loslassen | Anhalten: the gate under the hopper
const gateButton = button({ label: "Anhalten", primary: true, onClick: () => {
  setGate(!gate);
  sim.send("SetGate", gate);
}});
function setGate(open) {
  gate = open;
  gateButton.replaceChildren(open ? "Anhalten" : "Loslassen");
  gateButton.title = open ? "Den Schieber schließen" : "Den Schieber öffnen: die Kugeln fallen";
}
const dropButton = button({ label: "Eine Kugel", onClick: () => sim.send("DropOne") });
const tempoSlider = slider({ label: "Tempo", min: 0, max: TEMPI.length - 1, step: 1, value: tempoIndex,
                             format: (i) => tempoText(TEMPI[i]),
                             onInput: (i) => setTempo(i, true) });
tempoSlider.className = "speed";
tempoSlider.querySelector("label").className = "label-caps";
tempoSlider.title = "Tempo: 1 = Echtzeit";
const sound = soundButton({ onChange: (on) => sim.send("SetSound", on) });
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart: das Brett umdrehen", onClick: () => sim.send("Restart") }),
  gateButton,
  dropButton,
  tempoSlider,
  sound);
if (sound.on) sim.send("SetSound", true);                   // the viewer's last choice (audio starts on a click anyway)

function setTempo(index, send) {
  tempoIndex = Math.max(0, index);
  const input = tempoSlider.input;
  input.value = tempoIndex;
  tempoSlider.querySelector("output").textContent = tempoText(TEMPI[tempoIndex]);
  input.style.setProperty("--fill", `${100 * tempoIndex / (TEMPI.length - 1)}%`);
  if (send) sim.send("SetTimeScale", TEMPI[tempoIndex]);
}

const full = fullscreen(block, (on) => {
  const label = on ? "Vollbild beenden (Esc)" : "Vollbild";
  fullscreenButton.replaceChildren(icon(on ? "collapse" : "expand"));
  fullscreenButton.setAttribute("aria-label", label);
  fullscreenButton.title = label;
});
fullscreenButton.addEventListener("click", () => full.toggle());

// the tab's detail close up, and back; a double-click on the stage brings close what it points at (pins, bins or
// rail; Carlo, 2026-12-06: in the first two tabs the statistics could not be brought close), the next one goes back
function setCloseView(on, send = true) {
  closeView = on;
  if (send) sim.send("SetView", on ? scenario.detail : "start");
  closeButton.setAttribute("aria-pressed", on);
  const label = on ? "Zurück zum ganzen Brett" : DETAILS[scenario.detail];
  closeButton.setAttribute("aria-label", label);
  closeButton.title = on ? `${label} (Doppelklick)` : label;              // a double-click brings close its own spot
}
closeButton.addEventListener("click", () => setCloseView(!closeView));
stage.querySelector("canvas").addEventListener("dblclick", (e) => {
  if (closeView) { setCloseView(false); return; }
  const r = e.currentTarget.getBoundingClientRect();
  sim.send("SetViewAt", { x: (e.clientX - r.left) / r.width, y: 1 - (e.clientY - r.top) / r.height, detail: scenario.detail });
  setCloseView(true, false);
});


// ---- side panel (again on every scenario change) ----

// the balls' slider follows the cap the simulation reports (more rows or a skewed p: fewer balls fit the bins)
function setBallsMax(max) {
  maxBalls = max;
  if (!ballsSlider) return;
  const input = ballsSlider.input;
  input.max = Math.max(100, max);
  if (+input.value > max) input.value = max;
  ballsSlider.querySelector("output").textContent = `${num(+input.value)}`;
  input.style.setProperty("--fill", `${100 * (input.value - input.min) / (input.max - input.min)}%`);
}

function renderPanel() {
  const controls = {
    balls: () => (ballsSlider = slider({ label: "Kugeln", min: 100, max: Math.max(100, maxBalls), step: 100,
                                         value: Math.min(values.balls, maxBalls), format: (v) => num(v),
                                         onInput: (v) => { values.balls = v; sim.send("SetBalls", v); } })),
    rate: () => slider({ label: "Zufluss", min: 5, max: 100, step: 5, value: values.rate,
                         format: (v) => `${num(v)} Kugeln/s`,
                         onInput: (v) => { values.rate = v; sim.send("SetRate", v); } }),
    rows: () => slider({ label: "Reihen", min: 4, max: 32, step: 1, value: values.rows, format: (v) => num(v),
                         onInput: (v) => { values.rows = v; sim.send("SetRows", v); } }),
    p: () => slider({ label: "Wahrscheinlichkeit rechts", min: 0.1, max: 0.9, step: 0.05, value: values.p,
                      format: (v) => num(v, 2), onInput: (v) => { values.p = v; sim.send("SetBias", v); } }),
    sampleSize: () => slider({ label: "Kugeln je Stichprobe", min: 5, max: 100, step: 5, value: values.sampleSize,
                               format: (v) => num(v), onInput: (v) => { values.sampleSize = v; sim.send("SetSampleSize", v); } }),
    tilt: () => slider({ label: "Neigung des Bretts", min: -2, max: 2, step: 0.25, value: values.tilt,
                         format: (v) => `${v > 0 ? "+" : v < 0 ? "−" : ""}${num(Math.abs(v), 2)}°`,
                         onInput: (v) => { values.tilt = v; sim.send("SetTilt", v); } }),
  };
  ballsSlider = null;
  const experiment = section("Versuch", null, ...scenario.controls.map((c) => controls[c]()));

  // display chips by name; with the master switch off they are greyed out but keep their state
  const chips = scenario.helpers.map((key) => {
    const h = HELPERS[key];
    const c = chip({ content: h.name, color: h.color, pressed: show[key], title: h.title ?? h.name,
                     onChange: (on) => { show[key] = on; sendHelpers(); } });
    c.disabled = !helpersOn;
    return c;
  });
  const master = switchButton({ label: "Hilfen", checked: helpersOn, onChange: (on) => {
    helpersOn = on;
    chips.forEach((c) => { c.disabled = !on; });
    sendHelpers();
  }});
  const display = section("Anzeige", master, el("div", { class: "chip-grid" }, ...chips));

  panel.replaceChildren(experiment, display);
}


// ---- readouts on the stage (the sample tab shows its own), notices from the simulation ----

const readout = {};

function buildHud() {
  const rows = scenario.sample
    ? [["sample", "Stichprobe"], ["samples", "Stichproben"], ["last", "Letzter Mittelwert", true],
       ["spread", "Streuung der Mittelwerte"], ["means", "Mittel der Mittelwerte", true]]
    : [["balls", "Kugeln"], ["mean", "Mittelwert"], ["sd", "Standardabweichung"], ["error", "Fehler des Mittelwerts", true],
       ["path", "Weg der roten Kugel", true]];
  hud.replaceChildren();
  for (const key of Object.keys(readout)) delete readout[key];
  for (const [key, label, wideOnly] of rows) {
    const cls = wideOnly ? "wide-only" : null;
    readout[key] = el("dd", { class: cls }, "–");
    hud.append(el("dt", { class: cls, "data-key": key }, label), readout[key]);
  }
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);
const hide = (key, hidden) => {
  if (!readout[key]) return;
  readout[key].hidden = hidden;
  hud.querySelector(`dt[data-key="${key}"]`).hidden = hidden;
};
const k = (v, digits = 2) => (v < 0 ? "–" : num(v, digits));

sim.onMessage((m) => {
  if (m.type !== "state") return;
  if (m.gate !== gate && !m.flipping) setGate(m.gate);
  if (m.maxBalls !== maxBalls) setBallsMax(m.maxBalls);
  const collisions = m.model === "collisions";

  set("balls", `${num(m.landed)} `, el("small", {}, `von ${num(m.total)}`));
  set("mean", `${k(m.mean)} `, el("small", {}, collisions ? "Mitte " + num(m.expectedMean, 0) : `erwartet ${num(m.expectedMean, 2)}`));
  set("sd", `${k(m.sd)} `, el("small", {}, `${collisions ? "binomial" : "erwartet"} ${num(m.expectedSd, 2)}`));
  set("error", m.stdError < 0 ? "–" : `± ${num(m.stdError, 3)}`);
  hide("path", !(helpersOn && show.path) || !m.pathText);
  set("path", m.pathText ? `${m.pathText.length > 16 ? m.pathText.slice(0, 16) + "…" : m.pathText} ` : "–",
      m.pathBin >= 0 ? el("small", {}, `Fach ${m.pathBin}`) : "");

  set("sample", `${num(m.sampleLanded)} `, el("small", {}, `von ${num(m.sampleSize)} Kugeln`));
  set("samples", num(m.samples));
  set("last", k(m.lastSampleMean));
  set("spread", `${k(m.samplesSd)} `, el("small", {}, `σ/√N = ${num(m.expectedSamplesSd, 2)}`));
  set("means", `${k(m.samplesMean)} `, el("small", {}, `erwartet ${num(m.expectedMean, 2)}`));

  let message = "";
  if (m.flipping) message = "Das Brett wird umgedreht, die Kugeln laufen in den Trichter zurück.";
  else if (m.railFull) message = "Die Leiste ist voll. „Neustart“ räumt die Perlen ab.";
  else if (m.lagging && !m.paused) {
    message = `Ihr Gerät schafft dieses Tempo nicht ganz: etwa ${tempoText(m.actualTimeScale)} statt ${tempoText(m.timeScale)}.`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
