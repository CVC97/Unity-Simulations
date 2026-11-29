// Stirling-Motor – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of StirlingBridge (unity-simulations/Assets/Stirling/Scripts) and
// reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, switchButton, chip, iconButton, button, soundButton, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });
const pct = (share) => `${num(100 * share, share < 0.1 ? 1 : 0)} %`;
const sub = (symbol, index) => `<i>${symbol}</i><sub>${index}</sub>`;

// Tempo in 1-2-5 steps: slow motion to see the cycle, faster than real time for the thermal tabs (the head takes
// minutes to cool, as in the lecture hall). The controller's own factor, not Unity's time scale.
const TEMPI = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 20];
const tempoText = (v) => `${num(v, v < 0.1 ? 2 : v < 1 ? 1 : 0)} ×`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  gas:    { color: "#d9cfc4", name: "Gas" },
  ideal:  { color: "var(--cone-precession)", name: "Idealer Prozess", title: "Idealer Stirling-Prozess auf dem Oszilloskop" },
  energy: { color: "var(--heat)", name: "Energiefluss" },
  strobe: { color: "var(--paper)", name: "Stroboskop", title: "Stroboskop: friert die Bewegung ein (ab etwa 90 U/min)" },
};
const WITH_MASTER = ["labels"];                // no chip: the arrows' labels follow the master switch
const ALL_OFF = Object.fromEntries([...Object.keys(HELPERS), ...WITH_MASTER].map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state; tempo: the Tempo the tab starts with; controls: its sliders; helpers: the chips
// that can show something there; show: which are on; text: what to look at, one thing to try.

const SCENARIOS = [
  {
    id: "motor",
    title: "Motor",
    preset: { mode: "engine", heaterW: 200, warm: true, startRpm: 0 },
    tempo: 1,
    controls: ["heater"],
    helpers: ["gas", "ideal", "energy", "strobe"],
    show: { gas: true },
    text: `
      <h2>Ein Motor, der mit Wärme läuft</h2>
      <p>Zwei Wärmespeicher mit verschiedenen Temperaturen: oben der Kopf des Glaszylinders, von einer glühenden
      Wendel geheizt, unten der wassergekühlte Mantel. Die beiden Thermometer rechts zeigen ihre Temperaturen. Der
      dunkle Verdränger schiebt die Luft nur zwischen heißer und kalter Seite hin und her – er selbst verrichtet keine
      Arbeit. Das tut der Arbeitskolben darunter, der eine Viertelumdrehung hinterherläuft: Heiße Luft drückt stärker
      als kalte, beim Ausdehnen gewinnt er mehr Arbeit, als das Verdichten kostet.</p>
      <p>Das Oszilloskop daneben zeichnet den Druck über dem Volumen. Die Fläche der Schleife ist die Arbeit, die die
      Luft bei jeder Umdrehung abgibt.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Anwerfen und das Kopfthermometer beobachten: Der
      laufende Motor entzieht dem Kopf Wärme, er kühlt ab. Dann die Heizleistung verringern: Der Temperaturunterschied
      schrumpft, mit ihm die Schleife – bis der Motor stehen bleibt.</p>`,
  },
  {
    id: "cycle",
    title: "Vier Takte",
    preset: { mode: "engine", heaterW: 200, warm: true, startRpm: 500, phases: true },
    tempo: 0.1,
    controls: ["heater"],
    helpers: ["gas", "ideal", "energy"],
    show: { gas: true, ideal: true },
    text: `
      <h2>Vier Takte in Zeitlupe</h2>
      <p>Der ideale Stirling-Prozess hat vier Schritte: Verdichten bei kalter Luft, Erwärmen bei festem Volumen,
      Ausdehnen bei heißer Luft, Abkühlen bei festem Volumen. Das Oszilloskop nennt den Schritt, der gerade überwiegt,
      und zeigt gestrichelt den idealen Prozess: oben die Isotherme bei <i>T</i><sub>H</sub>, der Temperatur des
      Kopfes, unten die bei <i>T</i><sub>C</sub>, der des Kühlmantels.</p>
      <p>Im echten Motor laufen die Kolben gleichmäßig um, die Takte gehen ineinander über: Aus dem eckigen Kreisprozess
      wird eine runde Schleife mit viel kleinerer Fläche. Die Punkte im Zylinder zeigen, wo die Luft gerade ist und wie
      warm – ein Bild für Dichte und Temperatur, keine Moleküle. Wie im idealen Prozess hat die Luft dabei stets die
      Temperatur des Raums, in dem sie ist: Sie wird warm, weil sie zum Kopf geschoben wird, nicht weil sie verdichtet
      wird.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Auf den Verdränger achten: Er steht fast still,
      während der Kolben verdichtet, und schiebt die Luft dann rasch nach oben in die Hitze.</p>`,
  },
  {
    id: "load",
    title: "Mit Last",
    preset: { mode: "engine", heaterW: 200, warm: true, startRpm: 500, brake: true, load: 0.3 },
    tempo: 1,
    controls: ["heater", "load"],
    helpers: ["gas", "ideal", "energy", "strobe"],
    show: { energy: true },
    text: `
      <h2>Leistung und Wirkungsgrad</h2>
      <p>Ein Bremsband auf der Welle, mit einem Gewicht am Hebel, nimmt dem Motor Arbeit ab. Je größer die Last, desto
      langsamer läuft er. Die Leistung an der Bremse hat deshalb ein Maximum: Ohne Last wird nichts abgenommen, bei zu
      viel Last fehlt die Drehzahl.</p>
      <p>Nur ein Teil der Wärme ${sub("Q", "H")} wird zu Arbeit <i>W</i>, der Rest ${sub("Q", "C")} geht ins
      Kühlwasser. Selbst der ideale Prozess erreicht höchstens den Carnot-Wirkungsgrad
      <span class="formula">1 − <i>T</i><sub>C</sub>/<i>T</i><sub>H</sub></span> – die beiden Temperaturen stehen an
      den Isothermen auf dem Oszilloskop („Idealer Prozess“). Der echte Motor bleibt weit darunter.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Last schrittweise erhöhen und die Leistung an der
      Bremse ablesen. Bei zu viel Last bleibt der Motor stehen.</p>`,
  },
  {
    id: "fridge",
    title: "Kältemaschine",
    preset: { mode: "driven", heaterW: 0, warm: false, motorRpm: 300, direction: "forward" },
    tempo: 10,
    controls: ["motorRpm"],
    helpers: ["gas", "ideal", "energy", "strobe"],
    show: { gas: true, energy: true },
    text: `
      <h2>Angetrieben: eine Kältemaschine</h2>
      <p>Jetzt heizt niemand. Ein Elektromotor treibt die Maschine im selben Drehsinn wie zuvor. Oben dehnt sich die
      Luft aus und nimmt dabei Wärme auf, unten wird sie verdichtet und gibt Wärme an das Kühlwasser ab: Der Kopf wird
      kalt, unter 0 °C setzt sich Reif an. Jetzt ist der Kopf der kalte Wärmespeicher: Auf dem Oszilloskop gehört
      ihm die untere Isotherme, <i>T</i><sub>C</sub>.</p>
      <p>Auf dem Oszilloskop läuft die Schleife jetzt andersherum – die Arbeit kommt vom Motor. Das Tempo ist
      zehnfach, damit das Abkühlen nicht Minuten dauert.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Drehzahl ändern: Schneller kühlt stärker, kostet
      aber viel mehr Motorleistung – die Leistungszahl sinkt.</p>`,
  },
  {
    id: "heatpump",
    title: "Wärmepumpe",
    preset: { mode: "driven", heaterW: 0, warm: false, motorRpm: 300, direction: "backward" },
    tempo: 10,
    controls: ["motorRpm"],
    helpers: ["gas", "ideal", "energy", "strobe"],
    show: { gas: true, energy: true },
    text: `
      <h2>Andersherum gedreht: eine Wärmepumpe</h2>
      <p>Dreht der Motor die Maschine in die andere Richtung, tauschen die Räume ihre Rollen: Oben wird die Luft
      verdichtet und gibt Wärme ab, unten dehnt sie sich aus und holt Wärme aus dem Kühlwasser. Der Kopf wird warm.</p>
      <p>Die Leistungszahl sagt, wie viel Wärme je Arbeit am Kopf ankommt. Sie kann größer als 1 sein: Die Wärme wird
      nicht erzeugt, sondern gepumpt.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Zwischen Kältemaschine und Wärmepumpe wechseln: Nur
      die Drehrichtung ist anders.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[0];
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;                                       // the master switch over the chips
let paused = false;
let tempoIndex = TEMPI.indexOf(1);
let scopeView = false;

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
const driven = () => scenario.preset.mode === "driven";


function applyScenario(next) {
  scenario = next;
  values = { heaterW: 200, load: 0, motorRpm: 300, ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  setTempo(TEMPI.indexOf(next.tempo), false);
  sim.send("ApplyPreset", { ...values, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  pushButton.hidden = driven();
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
const pushButton = button({ label: "Anwerfen", primary: true, onClick: () => sim.send("Push") });
const tempoSlider = slider({ label: "Tempo", min: 0, max: TEMPI.length - 1, step: 1, value: tempoIndex,
                             format: (i) => tempoText(TEMPI[i]),
                             onInput: (i) => setTempo(i, true) });
tempoSlider.className = "speed";
tempoSlider.querySelector("label").className = "label-caps";
tempoSlider.title = "Tempo: 1 = Echtzeit";
const sound = soundButton({ onChange: (on) => sim.send("SetSound", on) });
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart", onClick: () => sim.send("Restart") }),
  pushButton,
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

// the oscilloscope's screen close up, and back (also by a double-click on the stage)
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


// ---- side panel (again on every scenario change) ----

function renderPanel() {
  const controls = {
    heater: () => slider({ label: "Heizleistung", min: 0, max: 300, step: 10, value: values.heaterW,
                           format: (v) => `${num(v)} W`,
                           onInput: (v) => { values.heaterW = v; sim.send("SetHeater", v); } }),
    load: () => slider({ label: "Last (Bremsmoment)", min: 0, max: 1, step: 0.02, value: values.load,
                         format: (v) => `${num(v, 2)} N·m`,
                         onInput: (v) => { values.load = v; sim.send("SetLoad", v); } }),
    motorRpm: () => slider({ label: "Motordrehzahl", min: 60, max: 900, step: 10, value: values.motorRpm,
                             format: (v) => `${num(v)} U/min`,
                             onInput: (v) => { values.motorRpm = v; sim.send("SetMotorRpm", v); } }),
  };
  const experiment = section("Versuch", null, ...scenario.controls.map((c) => controls[c]()));

  // display chips by name, one per row in the side panel; with the master switch off they are greyed out but keep
  // their state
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


// ---- readouts on the stage (engine and driven tabs show different ones), notices from the simulation ----

const readout = {};

function buildHud() {
  const rows = driven()
    ? [["rpm", "Drehzahl"], ["hot", "Kopf"], ["cold", "Kühlung", true], ["motor", "Motorleistung"],
       ["heat", values.direction === "backward" ? "Heizleistung" : "Kälteleistung", true], ["cop", "Leistungszahl"]]
    : [["rpm", "Drehzahl"], ["hot", "Kopf"], ["cold", "Kühlung", true], ["work", "Arbeit pro Umlauf", true],
       ["power", "Leistung"], ["eta", "Wirkungsgrad"]];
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
  // the parts are drawn slower than they run when the frames can't keep up (the readout stays true)
  const notes = [m.rpm < -1 ? "rückwärts" : "", m.displaySlowed ? "Bild verlangsamt" : ""].filter(Boolean).join(" · ");
  set("rpm", `${num(Math.abs(Math.round(m.rpm)))} U/min `, notes ? el("small", {}, notes) : "");
  set("hot", `${num(m.tHot)} °C`);
  set("cold", `${num(m.tCold, 1)} °C`);

  const valid = m.turnValid;
  if (m.mode === "driven") {
    const f = Math.abs(m.rpm) / 60;
    set("motor", valid ? `${num(m.motorPower, 1)} W` : "–");
    set("heat", valid ? `${num(Math.abs(m.qHot) * f, 1)} W` : "–");
    set("cop", valid ? `${num(m.cop, 1)} ` : "–",
        valid ? el("small", {}, m.carnotCop < 0 ? "Carnot –" : `Carnot ${num(m.carnotCop, 1)}`) : "");
  } else {
    set("work", valid ? `${num(m.workPerTurn, 2)} J` : "–");
    set("power", valid ? `${num(m.power, 1)} W ` : "–",
        valid && values.brake ? el("small", {}, `${num(m.brakePower, 1)} W an der Bremse`) : "");
    set("eta", valid && m.efficiency > 0 ? `${pct(m.efficiency)} ` : "–",
        valid && m.efficiency > 0 ? el("small", {}, `Carnot ${pct(m.carnot)}`) : "");
  }

  let message = "";
  if (m.stalled) message = "Zu viel Last: Der Motor ist stehen geblieben. Last verringern und neu anwerfen.";
  else if (m.lagging && !m.paused) {
    message = `Ihr Gerät schafft dieses Tempo nicht ganz: etwa ${tempoText(m.actualTimeScale)} statt ${tempoText(m.timeScale)}.`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
