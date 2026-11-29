// Verbrennungsmotor – the page around the simulation: scenarios, the Benzin | Diesel switch, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of CombustionBridge (unity-simulations/Assets/Combustion/Scripts)
// and reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, switchButton, chip, iconButton, button, soundButton, icon, section,
         el, scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });
const pct = (share) => `${num(100 * share, Math.abs(share) < 0.1 ? 1 : 0)} %`;
const kw = (watts) => Math.abs(watts) >= 1000 ? `${num(watts / 1000, 1)} kW` : `${num(watts)} W`;

// Tempo in 1-2-5 steps, down to deep slow motion: at 2000 rpm a cycle takes 60 ms, the burn a few. The controller's
// own factor, not Unity's time scale.
const TEMPI = [0.005, 0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1];
const tempoText = (v) => `${num(v, v < 0.01 ? 3 : v < 0.1 ? 2 : v < 1 ? 1 : 0)} ×`;

// the fuels: their compression ratio range and the usual value (the head is raised or lowered)
const FUELS = {
  petrol: { name: "Benzin", min: 6, max: 14, usual: 10 },
  diesel: { name: "Diesel", min: 10, max: 22, usual: 18 },
};
const STROKES = { intake: "Ansaugen", compression: "Verdichten", power: "Arbeiten", exhaust: "Ausstoßen" };


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  charge: { color: "#d9cfc4", name: "Ladung", title: "Die Ladung im Zylinder: Dichte und Temperatur" },
  ideal:  { color: "var(--cone-precession)", name: "Idealer Prozess", title: "Idealer Otto- bzw. Diesel-Prozess auf dem Oszilloskop" },
  energy: { color: "var(--heat)", name: "Energiefluss" },
  strobe: { color: "var(--paper)", name: "Stroboskop", title: "Stroboskop: friert das Arbeitsspiel ein" },
};
const WITH_MASTER = ["labels"];                // no chip: the arrows' labels follow the master switch
const ALL_OFF = Object.fromEntries([...Object.keys(HELPERS), ...WITH_MASTER].map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state (fuel added from the switch); tempo: the Tempo the tab starts with; controls: its
// sliders; helpers: the chips that can show something there; show: which are on; text(fuel): what to look at, one
// thing to try.

const SCENARIOS = [
  {
    id: "strokes",
    title: "Viertakt",
    preset: { mode: "free", startRpm: 850, phases: true, scale: "linear" },
    tempo: 0.02,
    controls: [],
    helpers: ["charge", "ideal", "strobe"],
    show: { charge: true },
    hud: "free",
    text: () => `
      <h2>Vier Takte, zwei Umdrehungen</h2>
      <p>Der Kolben läuft zweimal auf und ab, bis sich das Arbeitsspiel schließt: <b>Ansaugen</b> – das Einlassventil
      ist offen, der Kolben saugt frische Ladung an; <b>Verdichten</b> – beide Ventile zu; <b>Arbeiten</b> – die Ladung
      verbrennt, das heiße Gas drückt den Kolben hinunter; <b>Ausstoßen</b> – durch das Auslassventil. Die Nockenwelle
      läuft dafür halb so schnell wie die Kurbelwelle und öffnet die Ventile über Stößel, Stoßstangen und
      Kipphebel.</p>
      <p>Beim Benziner zündet eine Zündkerze das verdichtete Gemisch, und eine schwach blaue Flammenfront läuft durch
      den Brennraum. Beim Diesel wird nur Luft verdichtet, so stark, dass sie den eingespritzten Kraftstoff von selbst
      entzündet: Er verbrennt mit gelber, vom Ruß leuchtender Flamme. Die Punkte zeigen die Ladung – wie viel Gas im
      Zylinder ist und wie heiß es ist; ein Bild für Dichte und Temperatur, keine Moleküle.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Zwischen Benzin und Diesel wechseln und auf die Flamme
      achten. „Abstellen“ nimmt Kraftstoff und Zündung weg, der Motor läuft aus; „Starten“ wirft ihn mit dem
      Elektromotor wieder an.</p>`,
  },
  {
    id: "compare",
    title: "Otto und Diesel",
    preset: { mode: "bench", benchRpm: 2000, load: 1, scale: "linear" },
    tempo: 0.05,
    controls: [],
    helpers: ["charge", "ideal", "energy", "strobe"],
    show: { ideal: true },
    hud: "bench",
    text: () => `
      <h2>Zwei Arten, Wärme zuzuführen</h2>
      <p>Das Oszilloskop zeichnet den Druck über dem Volumen; die Fläche der Schleife ist die Arbeit je Arbeitsspiel.
      Beim Benziner verbrennt das Gemisch rasch um den oberen Totpunkt, der Druck schießt fast bei festem Volumen hoch –
      im idealen Otto-Prozess eine senkrechte Linie. Beim Diesel verbrennt der Kraftstoff, während er eingespritzt wird
      und der Kolben schon wieder abwärts läuft: Der Druck bleibt eine Weile oben – im idealen Diesel-Prozess eine
      waagrechte Linie. Der echte Diesel liegt dazwischen.</p>
      <p>Gestrichelt der ideale Prozess, mit Luft, gleicher Verdichtung und gleicher Wärme: Sein Wirkungsgrad ist eine
      Obergrenze. Der echte Motor verliert Wärme an die Wände, verbrennt nicht im Augenblick, und heißes Gas nimmt mehr
      Wärme auf, bevor es heißer wird, als kaltes.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Mehrmals zwischen Benzin und Diesel wechseln und
      Spitzendruck und Wirkungsgrad vergleichen. Der Diesel braucht dafür fast die doppelte Verdichtung.</p>`,
  },
  {
    id: "compression",
    title: "Verdichtung",
    preset: { mode: "bench", benchRpm: 2000, load: 1, scale: "linear" },
    tempo: 0.05,
    controls: ["compression", "spark"],
    helpers: ["charge", "ideal", "energy", "strobe"],
    show: { ideal: true },
    hud: "bench",
    text: () => `
      <h2>Höhere Verdichtung, besserer Wirkungsgrad</h2>
      <p>Je stärker das Gas vor der Verbrennung verdichtet wird, desto weiter kann es sich danach ausdehnen und Arbeit
      abgeben: Der ideale Otto-Prozess hat den Wirkungsgrad <span class="formula">1 − <i>ε</i><sup>1−<i>κ</i></sup></span>.
      Am Versuchsmotor lassen sich Kopf und Zylinder heben und senken; so ändert sich die Verdichtung
      <i>ε</i>, das Verhältnis von größtem zu kleinstem Volumen.</p>
      <p>Der Benziner stößt dabei an eine Grenze: Ab etwa <i>ε</i> = 10 entzündet sich das noch unverbrannte Gemisch vor
      der Flammenfront von selbst und verbrennt schlagartig – der Motor klopft, auf dem Oszilloskop klingelt der Druck.
      Das Klopfen beschädigt einen Motor. Der Diesel klopft nicht, braucht aber eine hohe Verdichtung: Darunter wird die
      Luft nicht heiß genug, um den Kraftstoff zu entzünden.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Beim Benziner die Verdichtung erhöhen, bis er klopft,
      und dann später zünden. Beim Diesel die Verdichtung senken, bis er aussetzt.</p>`,
  },
  {
    id: "partload",
    title: "Teillast",
    preset: { mode: "bench", benchRpm: 2000, load: 0.4, scale: "log" },
    tempo: 0.05,
    controls: ["load"],
    helpers: ["charge", "ideal", "energy", "strobe"],
    show: { energy: true },
    hud: "partload",
    text: () => `
      <h2>Weniger Leistung: drosseln oder weniger einspritzen</h2>
      <p>Ein Benziner braucht Luft und Kraftstoff im richtigen Verhältnis. Für weniger Leistung schließt die
      Drosselklappe im Ansaugrohr, und der Motor saugt gegen einen Unterdruck an. Auf dem Oszilloskop, hier
      logarithmisch, damit der Ladungswechsel um 1 bar sichtbar wird, öffnet sich unten eine zweite Schleife, die
      andersherum läuft: Arbeit, die der Motor für das Ansaugen aufbringen muss. Der Wirkungsgrad sinkt.</p>
      <p>Der Diesel hat keine Drosselklappe. Er saugt stets gleich viel Luft an und spritzt nur weniger Kraftstoff ein;
      sein Wirkungsgrad bleibt bei Teillast fast gleich. Das ist ein Grund, warum Dieselmotoren sparsamer sind.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Last bei beiden Motoren verringern und die
      Wirkungsgrade vergleichen. Die Drosselklappe sitzt rechts im Ansaugrohr, ihr Hebel zeigt die Stellung.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[0];
let fuel = "petrol";
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;
let paused = false;
let tempoIndex = TEMPI.indexOf(0.02);
let scopeView = false;
let scale = "linear";
let firing = true;

const block = document.getElementById("sim");
const stage = document.getElementById("stage");
const tabs = document.getElementById("scenarios");
const toolbar = document.getElementById("toolbar");
const panel = document.getElementById("panel");
const hud = document.getElementById("hud");
const textBox = document.getElementById("scenario-text");
const notice = document.getElementById("notice");
const fullscreenButton = document.getElementById("fullscreen");
const scopeButton = document.getElementById("scope-view");

const flags = () => (helpersOn ? { ...ALL_OFF, ...show, labels: true } : ALL_OFF);
const sendHelpers = () => sim.send("SetHelpers", flags());


// a tab or the fuel switch: a fresh start with the tab's preset (the fuel switch keeps the tab and the chips)
function applyScenario(next, keepChips = false) {
  const changedTab = next !== scenario;
  scenario = next;
  const range = FUELS[fuel];
  values = { load: 1, spark: 25, ...next.preset, fuel, compression: range.usual };
  scale = values.scale;
  if (!keepChips || changedTab) show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  if (changedTab || !keepChips) setTempo(TEMPI.indexOf(next.tempo), false);
  firing = true;
  sim.send("ApplyPreset", { ...values, firing: true, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text(fuel)));
  updateStartButton();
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
// Starten | Abstellen: fuel and ignition on or off (free: the machine cranks a standing engine; on the bench it drives it)
const startButton = button({ label: "Abstellen", primary: true, onClick: () => {
  firing = !firing;
  sim.send(firing ? "StartEngine" : "StopEngine");
  updateStartButton();
}});
function updateStartButton() {
  startButton.replaceChildren(firing ? "Abstellen" : "Starten");
  startButton.title = firing ? "Kraftstoff und Zündung aus" : "Kraftstoff und Zündung an";
}
const tempoSlider = slider({ label: "Tempo", min: 0, max: TEMPI.length - 1, step: 1, value: tempoIndex,
                             format: (i) => tempoText(TEMPI[i]),
                             onInput: (i) => setTempo(i, true) });
tempoSlider.className = "speed";
tempoSlider.querySelector("label").className = "label-caps";
tempoSlider.title = "Tempo: 1 = Echtzeit";
const sound = soundButton({ onChange: (on) => sim.send("SetSound", on) });
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart", onClick: () => { firing = true; updateStartButton(); applyScenario(scenario, true); } }),
  startButton,
  tempoSlider,
  sound);
if (sound.on) sim.send("SetSound", true);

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

function toggleScope() {
  scopeView = !scopeView;
  sim.send("SetView", scopeView ? "scope" : "engine");
  scopeButton.setAttribute("aria-pressed", scopeView);
  const label = scopeView ? "Zurück zum Motor" : "Bildschirm heranholen";
  scopeButton.setAttribute("aria-label", label);
  scopeButton.title = `${label} (Doppelklick)`;
}
scopeButton.addEventListener("click", toggleScope);
stage.querySelector("canvas").addEventListener("dblclick", toggleScope);


// ---- side panel (again on every scenario or fuel change) ----

function renderPanel() {
  const range = FUELS[fuel];
  const fuelSwitch = segmented({ label: "Kraftstoff", value: fuel,
    options: Object.entries(FUELS).map(([value, f]) => ({ value, label: f.name })),
    onChange: (value) => { if (value !== fuel) { fuel = value; applyScenario(scenario, true); } } });
  const controls = {
    compression: () => slider({ label: "Verdichtung ε", min: range.min, max: range.max, step: 0.5, value: values.compression,
                                format: (v) => num(v, 1),
                                onInput: (v) => { values.compression = v; sim.send("SetCompression", v); } }),
    spark: () => fuel !== "petrol" ? null
      : slider({ label: "Zündzeitpunkt", min: 0, max: 45, step: 1, value: values.spark,
                 format: (v) => `${num(v)}° vor OT`,
                 onInput: (v) => { values.spark = v; sim.send("SetSpark", v); } }),
    load: () => slider({ label: fuel === "petrol" ? "Last (Drosselklappe)" : "Last (Einspritzmenge)", min: 0.1, max: 1, step: 0.05,
                         value: values.load, format: (v) => pct(v),
                         onInput: (v) => { values.load = v; sim.send("SetLoad", v); } }),
  };
  const experiment = section("Versuch", null, fuelSwitch, ...scenario.controls.map((c) => controls[c]()).filter(Boolean));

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
  // the oscilloscope's scale is an instrument setting, not a helper: it stays with the helpers off
  const scaleSwitch = segmented({ label: "Oszilloskop", value: scale,
    options: [{ value: "linear", label: "p – V" }, { value: "log", label: "log p – log V" }],
    onChange: (value) => { scale = value; sim.send("SetScale", value); } });
  const display = section("Anzeige", master, el("div", { class: "chip-grid" }, ...chips), scaleSwitch);

  panel.replaceChildren(experiment, display);
}


// ---- readouts on the stage, notices from the simulation ----

const readout = {};

function buildHud() {
  const rows = {
    free: [["rpm", "Drehzahl"], ["stroke", "Takt"], ["pressure", "Druck"], ["gas", "Gas", true], ["power", "Leistung", true]],
    bench: [["rpm", "Drehzahl"], ["compression", "Verdichtung"], ["power", "Leistung"], ["eta", "Wirkungsgrad"],
            ["peak", "Spitzendruck", true]],
    partload: [["rpm", "Drehzahl"], ["intake", "Saugrohr"], ["power", "Leistung"], ["eta", "Wirkungsgrad"],
               ["fuel", "Kraftstoff", true]],
  }[scenario.hud];
  hud.replaceChildren();
  for (const key of Object.keys(readout)) delete readout[key];
  for (const [key, label, wideOnly] of rows) {
    const cls = wideOnly ? "wide-only" : null;
    readout[key] = el("dd", { class: cls }, "–");
    hud.append(el("dt", { class: cls }, label), readout[key]);
  }
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);

sim.onMessage((m) => {
  if (m.type !== "state") return;
  if (m.firing !== firing) { firing = m.firing; updateStartButton(); }
  const notes = [m.displaySlowed ? "Bild verlangsamt" : "", m.cranking ? "Anlasser" : ""].filter(Boolean).join(" · ");
  set("rpm", `${num(Math.abs(Math.round(m.rpm)))} U/min `, notes ? el("small", {}, notes) : "");
  set("stroke", STROKES[m.stroke] ?? "–");
  set("pressure", `${num(m.pressure, m.pressure < 10 ? 1 : 0)} bar`);
  set("gas", `${num(m.tGas)} °C`);
  set("compression", `ε = ${num(m.compression, 1)}`);
  set("intake", `${num(m.intakePressure, 2)} bar `, m.fuel === "petrol" ? el("small", {}, `Klappe ${num(m.throttleDeg)}°`) : "");

  const valid = m.cycleValid;
  const motored = valid && m.brakePower < 0;
  set("power", valid ? `${kw(m.power)} ` : "–",
      valid && m.mode === "bench" ? el("small", {}, motored ? "geschleppt" : `${kw(m.brakePower)} an der Bremse`) : "");
  set("eta", valid && m.efficiency > 0 ? `${pct(m.efficiency)} ` : "–",
      valid && m.efficiency > 0 ? el("small", {}, `ideal ${pct(m.idealEfficiency)}`) : "");
  set("peak", valid ? `${num(m.peakPressure)} bar` : "–");
  set("fuel", valid && m.fuelMg > 0 ? `${num(m.fuelMg, 1)} mg ` : "–",
      valid && m.fuelMg > 0 && m.lambda > 0 ? el("small", {}, `λ = ${num(m.lambda, m.lambda < 10 ? 2 : 0)}`) : "");

  let message = "";
  if (m.knocking && m.firing) {
    message = "Der Motor klopft: Das Gemisch vor der Flamme entzündet sich von selbst. Verdichtung senken oder später zünden.";
  } else if (m.misfire && m.firing && m.fuel === "diesel" && !m.cranking && valid) {
    message = "Keine Zündung: Die verdichtete Luft ist zu kalt, um den Diesel zu entzünden. Verdichtung erhöhen.";
  } else if (m.noStart) {
    message = "Der Motor springt nicht an.";
  } else if (m.stopped && !m.cranking) {
    message = "Der Motor steht. „Starten“ wirft ihn an.";
  } else if (m.lagging && !m.paused) {
    message = `Ihr Gerät schafft dieses Tempo nicht ganz: etwa ${tempoText(m.actualTimeScale)} statt ${tempoText(m.timeScale)}.`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
