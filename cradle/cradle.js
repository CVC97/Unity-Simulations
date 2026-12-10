// Kugelstoßpendel – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of CradleBridge (unity-simulations/Assets/Cradle/Scripts) and
// reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, switchButton, chip, iconButton, button, soundButton, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });

// Tempo in 1-2-5 steps (the controller's own factor, not Unity's time scale); up to 1 except in Abklingen (Zeitraffer)
const TEMPI = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10];
const tempoText = (v) => `${num(v, v < 0.1 ? 2 : v < 1 ? 1 : 0)} ×`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  momentum: { color: "var(--paper)", name: "Impuls", title: "Der Impuls jeder Kugel als weißer Pfeil" },
  force:    { color: "var(--red)", name: "Kraft", title: "Die Kräfte zwischen zwei sich berührenden Kugeln (nur in der Zeitlupe zu sehen)" },
  energy:   { color: "var(--cone-precession)", name: "Energie", title: "Unter jeder Kugel ihre Lage- (grau) und Bewegungsenergie (weiß), rot die Energie in der Verformung, rechts die Summe" },
};
const ALL_OFF = Object.fromEntries(Object.keys(HELPERS).map((k) => [k, false]));

const MATERIALS = [
  { value: "aluminium", label: "Aluminium" },
  { value: "steel", label: "Stahl" },
  { value: "carbide", label: "Hartmetall" },
  { value: "lead", label: "Blei" },
];


// ---- scenarios ----
// preset: the complete start state; tempo, maxTempo: the Tempo it starts with and the slider's end; controls: its
// controls; helpers: the chips that can show something there; show: which are on; hud: its readouts; text: what to
// look at, one thing to try.

const BASE = { balls: 5, liftLeft: 1, liftRight: 0, angleDeg: 30, contact: "touching", gapMm: 1, oddMaterial: "steel",
               oddPlace: "end", slowMotion: false, released: false };

const SCENARIOS = [
  {
    id: "cradle",
    title: "Kugelstoßpendel",
    preset: {},
    tempo: 1, maxTempo: 1,
    controls: ["liftLeft", "liftRight", "balls", "angle", "slowMotion"],
    helpers: ["momentum", "energy"],
    show: { momentum: true },
    hud: [["impacts", "Stöße"], ["after", "Nach dem Stoß"], ["slow", "Zeitlupe"]],
    text: `
      <h2>Eine hinein, eine hinaus</h2>
      <p>Die linke Kugel trifft die Reihe und bleibt stehen; die rechte fliegt fast genauso hoch hinaus. Hebt man zwei
      Kugeln, fliegen zwei hinaus. Impuls und Energie bleiben dabei erhalten – das schließt aus, dass eine Kugel mit
      doppelter Geschwindigkeit hinausfliegt: Dann hätte sie den richtigen Impuls, aber die doppelte Energie.</p>
      <p>Doch zwei Erhaltungssätze sind zwei Gleichungen, und fünf Kugeln haben fünf Geschwindigkeiten. Was wirklich
      geschieht, hängt davon ab, wie die Kugeln sich beim Stoß verformen. Oben links steht, wie schnell jede Kugel
      nach dem Stoß ist: Ganz in Ruhe bleiben die anderen nicht.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Links zwei und rechts eine Kugel heben: Wer fliegt
      wohin? Mit „Zeitlupe beim Stoß“ sehen Sie den Stoß selbst.</p>`,
  },
  {
    id: "slow",
    title: "Zeitlupe",
    preset: { slowMotion: true },
    tempo: 1, maxTempo: 1,
    controls: ["contact", "liftLeft", "angle", "slowMotion"],
    helpers: ["momentum", "force", "energy"],
    show: { momentum: true, force: true },
    hud: [["slow", "Zeitlupe"], ["duration", "Stoßdauer"], ["force", "Größte Kraft"], ["squeeze", "Größte Eindrückung"],
          ["after", "Nach dem Stoß", true]],
    text: `
      <h2>Der Stoß von innen</h2>
      <p>Kurz vor dem Stoß bremst die Simulation ab, bis sie über zehntausendmal langsamer läuft. Die Kugeln bewegen
      sich dabei kaum – sie drücken sich nur um wenige hundertstel Millimeter ein. Aber die Pfeile zeigen, was durch
      sie hindurchläuft: Die Kraft springt von Berührstelle zu Berührstelle, der Impuls wandert von Kugel zu Kugel.
      Auf dem Oszilloskop stehen die Kräfte aller Berührstellen untereinander.</p>
      <p>Berühren sich die Kugeln, läuft ein Kraftstoß durch die Reihe, der mehrere Kugeln zugleich erfasst; er
      hinterlässt kleine Geschwindigkeiten. Mit einem Spalt von einem Millimeter zwischen den Kugeln zerfällt der
      Vorgang in einzelne Stöße von je zwei Kugeln, und jeder gibt die Geschwindigkeit ganz weiter.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>„Mit Spalt“ wählen: Auf dem Oszilloskop werden aus
      den überlappenden Höckern vier getrennte, und hinterher ruhen alle Kugeln bis auf die letzte.</p>`,
  },
  {
    id: "odd",
    title: "Andere Kugel",
    preset: { oddMaterial: "aluminium" },
    tempo: 1, maxTempo: 1,
    controls: ["material", "place", "angle", "contact", "slowMotion"],
    helpers: ["momentum", "energy"],
    show: { energy: true },
    hud: [["first", "Nach dem ersten Stoß"], ["firstLoss", "Energieverlust"], ["impacts", "Stöße"], ["slow", "Zeitlupe"]],
    text: `
      <h2>Wenn die Massen verschieden sind</h2>
      <p>Eine Kugel ist hier aus einem anderen Material, gleich groß, aber leichter oder schwerer. Eine leichte Kugel
      aus Aluminium prallt von der Reihe zurück, eine schwere aus Hartmetall schiebt mehrere Kugeln hinaus. Impuls und
      Energie bleiben auch hier erhalten; sie verteilen sich nur anders.</p>
      <p>Blei ist weich: Es verformt sich beim Stoß bleibend, und der größte Teil der Bewegungsenergie wird zu Wärme.
      Der Impuls bleibt trotzdem erhalten – die Reihe bewegt sich danach langsam weiter.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Hartmetallkugel in die Mitte setzen: Eine
      Stahlkugel trifft auf eine schwere Kugel in der Reihe.</p>`,
  },
  {
    id: "decay",
    title: "Abklingen",
    preset: { released: true },
    tempo: 5, maxTempo: 10,
    controls: ["liftLeft", "balls", "angle"],
    helpers: ["energy", "momentum"],
    show: { energy: true },
    hud: [["energy", "Energie"], ["common", "davon Gleichtakt"], ["impacts", "Stöße"], ["time", "Zeit"]],
    text: `
      <h2>Am Ende schwingen alle</h2>
      <p>Bei jedem Stoß bleiben kleine Geschwindigkeiten zurück, und bei jedem Stoß geht ein wenig Energie in Wärme
      über. Nach einigen Dutzend Stößen ist vom sauberen Klack nichts mehr übrig: Alle Kugeln schwingen gemeinsam,
      wie ein einziges Pendel.</p>
      <p>Das Gemeinsame übersteht die Stöße, denn Kugeln, die sich gemeinsam bewegen, stoßen nicht. Verloren geht nur
      die Energie der Bewegung der Kugeln gegeneinander. Hebt man eine von fünf Kugeln, steckt von Anfang an ein
      Fünftel der Energie im gemeinsamen Schwingen – ungefähr so viel bleibt am Ende übrig.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Zwei Kugeln heben: Jetzt stecken zwei Fünftel im
      Gleichtakt, und es bleibt mehr übrig.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[0];
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;                                       // the master switch over the chips
let paused = false;
let tempoIndex = TEMPI.indexOf(1);
let closeView = false;
let sliders = {};                                           // the panel's sliders by key, to follow the simulation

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

const flags = () => (helpersOn ? { ...ALL_OFF, ...show, labels: true } : { ...ALL_OFF, labels: false });
const sendHelpers = () => sim.send("SetHelpers", flags());


function applyScenario(next) {
  scenario = next;
  values = { ...BASE, ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  buildTempo();
  setTempo(TEMPI.indexOf(next.tempo), false);
  setCloseView(false, false);
  sim.send("ApplyPreset", { ...values, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  releaseButton.disabled = values.released;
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
// Loslassen: the lifted balls fall; greyed while they swing (Neustart lifts them again)
const releaseButton = button({ label: "Loslassen", primary: true, onClick: () => {
  sim.send("Release");
  releaseButton.disabled = true;
}});
releaseButton.title = "Die gehobenen Kugeln loslassen";
let tempoSlider = null;
const tempoHolder = el("div", { class: "tempo-holder", style: "display: contents" });
const sound = soundButton({ onChange: (on) => sim.send("SetSound", on) });
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart: die Kugeln wieder heben", onClick: () => sim.send("Restart") }),
  releaseButton,
  tempoHolder,
  sound);
if (sound.on) sim.send("SetSound", true);                   // the viewer's last choice (audio starts on a click anyway)

// the Tempo slider for the tab's range (Abklingen goes up to 10 ×)
function buildTempo() {
  const last = TEMPI.indexOf(scenario.maxTempo);
  tempoSlider = slider({ label: "Tempo", min: 0, max: last, step: 1, value: Math.min(tempoIndex, last),
                         format: (i) => tempoText(TEMPI[i]), onInput: (i) => setTempo(i, true) });
  tempoSlider.className = "speed";
  tempoSlider.querySelector("label").className = "label-caps";
  tempoSlider.title = scenario.maxTempo > 1 ? "Tempo: 1 = Echtzeit, darüber Zeitraffer" : "Tempo: 1 = Echtzeit";
  tempoHolder.replaceChildren(tempoSlider);
}

function setTempo(index, send) {
  const last = TEMPI.indexOf(scenario.maxTempo);
  tempoIndex = Math.max(0, Math.min(index, last));
  const input = tempoSlider.input;
  input.value = tempoIndex;
  tempoSlider.querySelector("output").textContent = tempoText(TEMPI[tempoIndex]);
  input.style.setProperty("--fill", `${100 * tempoIndex / last}%`);
  if (send) sim.send("SetTimeScale", TEMPI[tempoIndex]);
}

const full = fullscreen(block, (on) => {
  const label = on ? "Vollbild beenden (Esc)" : "Vollbild";
  fullscreenButton.replaceChildren(icon(on ? "collapse" : "expand"));
  fullscreenButton.setAttribute("aria-label", label);
  fullscreenButton.title = label;
});
fullscreenButton.addEventListener("click", () => full.toggle());

// the struck contact close up, and back; a double-click brings close what it points at (a contact, or the
// oscilloscope's screen), the next one goes back
function setCloseView(on, send = true) {
  closeView = on;
  if (send) sim.send("SetView", on ? "contact" : "start");
  closeButton.setAttribute("aria-pressed", on);
  const label = on ? "Zurück zur ganzen Reihe" : "Stoß heranholen";
  closeButton.setAttribute("aria-label", label);
  closeButton.title = on ? `${label} (Doppelklick)` : label;
}
closeButton.addEventListener("click", () => setCloseView(!closeView));
stage.querySelector("canvas").addEventListener("dblclick", (e) => {
  if (closeView) { setCloseView(false); return; }
  const r = e.currentTarget.getBoundingClientRect();
  sim.send("SetViewAt", { x: (e.clientX - r.left) / r.width, y: 1 - (e.clientY - r.top) / r.height, detail: "contact" });
  setCloseView(true, false);
});


// ---- side panel (again on every scenario change) ----

function renderPanel() {
  const controls = {
    balls: () => slider({ label: "Kugeln im Gestell", min: 2, max: 7, step: 1, value: values.balls, format: (v) => num(v),
                          onInput: (v) => { values.balls = v; sim.send("SetBalls", v); } }),
    liftLeft: () => slider({ label: "Links gehoben", min: 0, max: 4, step: 1, value: values.liftLeft, format: (v) => num(v),
                             onInput: (v) => { values.liftLeft = v; sim.send("SetLiftLeft", v); } }),
    liftRight: () => slider({ label: "Rechts gehoben", min: 0, max: 4, step: 1, value: values.liftRight, format: (v) => num(v),
                              onInput: (v) => { values.liftRight = v; sim.send("SetLiftRight", v); } }),
    angle: () => slider({ label: "Auslenkung", min: 10, max: 45, step: 5, value: values.angleDeg, format: (v) => `${num(v)}°`,
                          onInput: (v) => { values.angleDeg = v; sim.send("SetAngle", v); } }),
    contact: () => segmented({ label: "Kontakt", value: values.contact,
                               options: [{ value: "touching", label: "Berührend" }, { value: "gap", label: "Mit Spalt" }],
                               onChange: (v) => { values.contact = v; sim.send("SetContact", v); } }),
    material: () => segmented({ label: "Andere Kugel", value: values.oddMaterial, options: MATERIALS,
                                onChange: (v) => { values.oddMaterial = v; sim.send("SetOddMaterial", v); } }),
    place: () => segmented({ label: "Platz", value: values.oddPlace,
                             options: [{ value: "end", label: "Außen" }, { value: "middle", label: "Mitte" }],
                             onChange: (v) => { values.oddPlace = v; sim.send("SetOddPlace", v); } }),
    slowMotion: () => segmented({ label: "Zeitlupe beim Stoß", value: values.slowMotion ? "on" : "off",
                                  options: [{ value: "off", label: "Aus" }, { value: "on", label: "Ein" }],
                                  onChange: (v) => { values.slowMotion = v === "on"; sim.send("SetSlowMotion", values.slowMotion); } }),
  };
  sliders = {};
  const rows = scenario.controls.map((c) => {
    const row = controls[c]();
    if (row.input) sliders[c] = row;
    return row;
  });
  const experiment = section("Versuch", null, ...rows);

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

// a slider follows the simulation (it may clamp: no more balls lifted than hang in the frame)
function follow(key, value) {
  const row = sliders[key];
  if (!row || +row.input.value === value || document.activeElement === row.input) return;
  row.input.value = value;
  row.querySelector("output").textContent = num(value);
  row.input.style.setProperty("--fill", `${100 * (value - row.input.min) / (row.input.max - row.input.min)}%`);
}


// ---- readouts on the stage, notices from the simulation ----

const readout = {};

function buildHud() {
  hud.replaceChildren();
  for (const key of Object.keys(readout)) delete readout[key];
  for (const [key, label, wideOnly] of scenario.hud) {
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
const percent = (v) => `${v < -0.0005 ? "−" : ""}${num(Math.abs(100 * v))}`;
// 12 500-fach: two significant digits
const slowText = (f) => {
  const s = 1 / f;
  const digits = Math.pow(10, Math.max(0, Math.floor(Math.log10(s)) - 1));
  return `${num(Math.round(s / digits) * digits)}-fach langsamer`;
};

sim.onMessage((m) => {
  if (m.type !== "state") return;
  releaseButton.disabled = m.stage !== "lifted";
  follow("liftLeft", m.liftLeft);
  follow("liftRight", m.liftRight);
  follow("balls", m.balls);
  const last = m.lastImpact;                                // the last finished impact
  const live = m.impact.valid ? m.impact : last;           // the running one while it runs

  set("impacts", num(m.impacts));
  set("after", last.valid ? `${last.velocitiesAfter.map(percent).join(" · ")} %` : "–");
  const slowing = m.slowdown < 0.999;
  hide("slow", scenario.id !== "slow" && !slowing);
  set("slow", slowing ? slowText(m.slowdown) : m.slowMotion ? "Echtzeit" : "aus");
  set("duration", live.valid ? `${num(Math.max(...live.durationUs))} µs ` : "–",
      live.valid && live.durationUs.length > 1 ? el("small", {}, "die längste Berührung") : "");
  set("force", live.valid ? `${num(live.peakForceKn, 1)} kN` : "–");
  set("squeeze", live.valid ? `${num(live.maxCompressionUm, 0)} µm` : "–");
  const first = m.firstImpact;
  set("first", first.valid ? `${first.velocitiesAfter.map(percent).join(" · ")} %` : "–");
  set("firstLoss", first.valid ? `${num(100 * first.energyLoss, 0)} % ` : "–", el("small", {}, "im ersten Stoß"));
  set("loss", last.valid ? `${num(100 * last.energyLoss, 1)} % ` : "–", el("small", {}, "im letzten Stoß"));
  const start = Math.max(1e-9, m.energyStart);
  set("energy", `${num(100 * m.energy / start)} %`, el("small", {}, " des Anfangs"));
  set("common", `${num(100 * m.energyCommon / Math.max(1e-9, m.energy))} %`);
  set("time", `${num(m.time, 0)} s`);

  let message = "";
  if (m.lagging && !m.paused) {
    message = `Bild verlangsamt: Ihr Gerät schafft dieses Tempo nicht ganz (etwa ${tempoText(m.actualTimeScale / Math.max(m.slowdown, 1e-9))} statt ${tempoText(m.timeScale)}).`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
