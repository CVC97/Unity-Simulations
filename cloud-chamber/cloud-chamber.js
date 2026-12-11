// Nebelkammer – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of CloudBridge (unity-simulations/Assets/CloudChamber/Scripts)
// and reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, chip, iconButton, button, icon, section, el, switchButton,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });

// Tempo in 1-2-5 steps (the controller's own factor, not Unity's time scale); up to 1, in Langzeit up to 20
const TEMPI = [0.1, 0.2, 0.5, 1, 2, 5, 10, 20];
const tempoText = (v) => `${num(v, v < 1 ? 1 : 0)} ×`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  labels: { color: "var(--paper)", name: "Teilchen", title: "An jeder frischen Spur, was sie hinterlassen hat: α, β⁻, e⁻, μ" },
  ruler:  { color: "var(--paper)", name: "Maßstab", title: "Ein Zentimeterraster auf der Platte" },
  paths:  { color: "var(--paper)", name: "Bahn", title: "Wo die Teilchen außerhalb der empfindlichen Schicht fliegen: die ganze Bahn eines Myons von oben bis in die Platte" },
  field:  { color: "var(--cone-precession)", name: "Feld", title: "Das Magnetfeld in der Schicht: ⊙ nach oben, ⊗ nach unten, die Größe nach der Stärke" },
};
const ALL_OFF = Object.fromEntries(Object.keys(HELPERS).map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state; controls: its controls; helpers: the chips that can show something there; show:
// which are on; holder: the source can be put in and taken out; view: the stage button's close view; text: what to look
// at, one thing to try.

const BASE = { source: "none", sourceIn: false, absorber: "none", field: 0, exposure: "live" };

const SCENARIOS = [
  {
    id: "background",
    title: "Hintergrund",
    preset: {},
    controls: ["exposure"],
    helpers: ["labels", "paths", "ruler"],
    show: { labels: true },
    holder: false, view: "top",
    text: `
      <h2>Was immer da ist</h2>
      <p>Über der kalten Platte ist die Luft mit Alkoholdampf übersättigt. Fliegt ein geladenes Teilchen hindurch, reißt
      es Elektronen aus den Molekülen; an den Ionen kondensiert der Dampf zu Tröpfchen, und die Bahn wird für ein, zwei
      Sekunden als weißer Strich sichtbar.</p>
      <p>Auch ohne Präparat ist die Kammer nie leer. Die meisten geraden, dünnen Spuren kommen aus der Höhenstrahlung:
      Myonen, die hoch in der Atmosphäre entstehen und bis zum Erdboden fliegen – über dreißig in jeder Sekunde durch
      diese Platte. Steile hinterlassen nur kurze Striche, flache lange. Dazwischen dünne, gewundene Spuren von
      Elektronen und ab und zu eine kurze, dicke Spur: ein Alphateilchen aus dem Radon der Raumluft.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>„Bahn“ einschalten: Die kurzen Striche sind Myonen,
      die steil durch die dünne empfindliche Schicht fliegen. Ein Doppelklick auf eine Spur misst sie.</p>`,
  },
  {
    id: "alpha",
    title: "Alphastrahler",
    preset: { source: "am241", sourceIn: true },
    controls: ["sourceIn", "alphaSource", "paper", "exposure"],
    helpers: ["labels", "ruler", "paths"],
    show: { ruler: true },
    holder: true, view: "source",
    text: `
      <h2>Alle gleich weit</h2>
      <p>Americium-241 sendet Alphateilchen mit fast genau derselben Energie aus. Sie ionisieren dicht – daher die dicken
      Spuren – und kommen nach fast derselben Strecke zur Ruhe: Die Reichweite ist scharf, hier etwa dreieinhalb
      Zentimeter. Gegen Ende ist die Spur noch dichter, denn ein langsames Teilchen ionisiert pro Zentimeter mehr.</p>
      <p>Viele Spuren sind kürzer: Sie laufen schräg aus der nur einen Zentimeter dicken empfindlichen Schicht hinaus. Ein
      Blatt Papier vor der Quelle hält alle Alphateilchen auf.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Radium-226 wählen und „Langzeit“ belichten: Seine
      Zerfallskette sendet Alphateilchen mit vier Energien aus – vier scharfe Reichweiten. Ein Doppelklick auf eine Spur,
      die ganz in der Schicht liegt, gibt ihre Energie aus der Reichweite.</p>`,
  },
  {
    id: "beta",
    title: "Betastrahler",
    preset: { source: "sr90", sourceIn: true },
    controls: ["sourceIn", "aluminium", "exposure"],
    helpers: ["labels", "ruler", "paths"],
    show: { labels: true },
    holder: true, view: "source",
    text: `
      <h2>Leicht und schnell</h2>
      <p>Strontium-90 und sein Folgekern Yttrium-90 senden Elektronen aus, mit Energien über einen weiten Bereich: Beim
      Betazerfall teilen sich Elektron und Antineutrino die Energie. Ein schnelles Elektron ionisiert nur schwach; seine
      Spur ist dünn und lang, oft länger als die Kammer. Weil es so leicht ist, wird es an den Atomen immer wieder
      abgelenkt, und gegen Ende, wenn es langsam ist, windet sich die Spur.</p>
      <p>Eine scharfe Reichweite wie bei den Alphateilchen gibt es nicht. Ein Millimeter Aluminium hält die Elektronen des
      Strontiums auf; von den schnelleren des Yttriums kommt ein Teil hindurch.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Aluminium vor die Quelle setzen und mit „Keiner“
      vergleichen, am besten mit „Langzeit“.</p>`,
  },
  {
    id: "thoron",
    title: "Thoron",
    preset: { source: "thoron" },
    controls: ["exposure"],
    helpers: ["labels", "ruler", "paths"],
    show: { labels: true },
    holder: false, view: "top",
    text: `
      <h2>Zwei Zerfälle an einem Punkt</h2>
      <p>Ein alter Glühstrumpf enthält Thorium. In seiner Zerfallskette entsteht das Edelgas Thoron (Radon-220), das aus
      dem Gewebe in die Kammer gelangt und sich über die Platte verteilt. Es zerfällt mit einer Halbwertszeit von knapp
      einer Minute zu Polonium-216, und das zerfällt schon nach Bruchteilen einer Sekunde weiter (Halbwertszeit
      0,145&nbsp;s) – am selben Ort.</p>
      <p>So erscheinen zwei Alphaspuren aus einem Punkt kurz nacheinander: ein V. Die Zerfallskette wird direkt
      sichtbar.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Das Tempo auf 0,2 stellen: Der zweite Arm des V
      erscheint deutlich nach dem ersten.</p>`,
  },
  {
    id: "field",
    title: "Magnetfeld",
    preset: { source: "sr90", sourceIn: true, field: 0.1 },
    controls: ["sourceIn", "fieldStrength", "fieldDirection", "exposure"],
    helpers: ["field", "labels", "ruler", "paths"],
    show: { field: true },
    holder: true, view: "source",
    text: `
      <h2>Kreise im Feld</h2>
      <p>Unter der Platte liegt ein starker Magnet; sein Feld steht senkrecht in der Schicht. Die Lorentzkraft zwingt
      die Elektronen auf Kreisbögen: Je größer der Impuls, desto größer der Radius, r = p/(eB). Elektronen von einigen
      hundert Kiloelektronenvolt laufen auf Kreisen von wenigen Zentimetern, langsame drehen enge Spiralen. Am Rand
      des Magneten wird das Feld schwächer und die Bögen weiter.</p>
      <p>Alphateilchen und Myonen werden kaum abgelenkt, aus verschiedenen Gründen: Ein Alphateilchen ist zwar
      langsam, aber schwer – sein Impuls ist groß. Ein Myon ist schnell, und sein Impuls ist noch größer. Ihre Radien
      wären Meter.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Ein Doppelklick auf einen Bogen misst seinen Radius
      und daraus den Impuls. „Nach unten“ kehrt das Feld um und mit ihm den Drehsinn: An ihm erkennt man die
      Ladung.</p>`,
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
let sourceControl = null;                                   // the panel's [Eingesetzt | Entfernt], kept in step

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

const flags = () => (helpersOn ? { ...ALL_OFF, ...show } : { ...ALL_OFF });
const sendHelpers = () => sim.send("SetHelpers", flags());
const maxTempo = () => (values.exposure === "long" ? 20 : 1);


function applyScenario(next) {
  scenario = next;
  values = { ...BASE, ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  tempoIndex = TEMPI.indexOf(1);
  buildTempo();
  sim.send("ApplyPreset", { ...values, tab: next.id, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  sourceButton.hidden = !next.holder;
  updateSourceButton();
  const label = next.view === "source" ? "Quelle heranholen" : "Von oben";
  closeButton.dataset.label = label;
  setCloseView(false, false);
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
// Quelle einsetzen / entfernen: the red primary, kept in step with the panel
const sourceButton = button({ label: "Quelle entfernen", primary: true, onClick: () => setSourceIn(!values.sourceIn) });
function updateSourceButton() {
  sourceButton.lastChild.textContent = values.sourceIn ? "Quelle entfernen" : "Quelle einsetzen";
  sourceButton.title = values.sourceIn ? "Die Quelle aus der Kammer ziehen" : "Die Quelle in die Kammer schieben";
}
function setSourceIn(on) {
  values.sourceIn = on;
  sim.send("SetSourceIn", on);
  updateSourceButton();
  sourceControl?.querySelectorAll("button").forEach((b, i) => b.setAttribute("aria-pressed", i === (on ? 0 : 1)));
}
let tempoSlider = null;
const tempoHolder = el("div", { class: "tempo-holder", style: "display: contents" });
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart: die Kammer leeren", onClick: () => sim.send("Restart") }),
  sourceButton,
  tempoHolder);

// the Tempo slider for the exposure's range (Langzeit goes up to 20 ×)
function buildTempo() {
  const last = TEMPI.indexOf(maxTempo());
  tempoIndex = Math.min(tempoIndex, last);
  tempoSlider = slider({ label: "Tempo", min: 0, max: last, step: 1, value: tempoIndex,
                         format: (i) => tempoText(TEMPI[i]), onInput: (i) => setTempo(i, true) });
  tempoSlider.className = "speed";
  tempoSlider.querySelector("label").className = "label-caps";
  tempoSlider.title = maxTempo() > 1 ? "Tempo: 1 = Echtzeit, darüber Zeitraffer" : "Tempo: 1 = Echtzeit";
  tempoHolder.replaceChildren(tempoSlider);
}

function setTempo(index, send) {
  const last = TEMPI.indexOf(maxTempo());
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

// the close view of the tab (the source from above, or the plate from above), and back
function setCloseView(on, send = true) {
  closeView = on;
  if (send) sim.send("SetView", on ? scenario.view : "start");
  closeButton.setAttribute("aria-pressed", on);
  const label = on ? "Zurück zur ganzen Kammer" : (closeButton.dataset.label || "Quelle heranholen");
  closeButton.setAttribute("aria-label", label);
  closeButton.title = label;
}
closeButton.addEventListener("click", () => setCloseView(!closeView));
// a double-click measures the track under the pointer (or ends the measurement)
stage.querySelector("canvas").addEventListener("dblclick", (e) => {
  const r = e.currentTarget.getBoundingClientRect();
  sim.send("PickAt", { x: (e.clientX - r.left) / r.width, y: 1 - (e.clientY - r.top) / r.height });
});


// ---- side panel (again on every scenario change) ----

function renderPanel() {
  sourceControl = null;
  const controls = {
    sourceIn: () => (sourceControl = segmented({ label: "Quelle", value: values.sourceIn ? "in" : "out",
                     options: [{ value: "in", label: "Eingesetzt" }, { value: "out", label: "Entfernt" }],
                     onChange: (v) => setSourceIn(v === "in") })),
    alphaSource: () => segmented({ label: "Präparat", value: values.source,
                       options: [{ value: "am241", label: "Am-241" }, { value: "ra226", label: "Ra-226" }],
                       onChange: (v) => { values.source = v; sim.send("SetSource", v); } }),
    paper: () => segmented({ label: "Absorber", value: values.absorber,
                 options: [{ value: "none", label: "Keiner" }, { value: "paper", label: "Papier" }],
                 onChange: (v) => { values.absorber = v; sim.send("SetAbsorber", v); } }),
    aluminium: () => segmented({ label: "Absorber", value: values.absorber,
                     options: [{ value: "none", label: "Keiner" }, { value: "aluminium", label: "Aluminium 1 mm" }],
                     onChange: (v) => { values.absorber = v; sim.send("SetAbsorber", v); } }),
    fieldStrength: () => slider({ label: "Feldstärke", min: 0.02, max: 0.2, step: 0.01, value: Math.abs(values.field),
                         format: (v) => `${num(v, 2)} T`,
                         onInput: (v) => { values.field = Math.sign(values.field || 1) * v; sim.send("SetField", values.field); } }),
    fieldDirection: () => segmented({ label: "Feld", value: values.field >= 0 ? "up" : "down",
                          options: [{ value: "up", label: "Nach oben" }, { value: "down", label: "Nach unten" }],
                          onChange: (v) => { values.field = (v === "up" ? 1 : -1) * Math.abs(values.field); sim.send("SetField", values.field); } }),
    exposure: () => segmented({ label: "Belichtung", value: values.exposure,
                    options: [{ value: "live", label: "Live" }, { value: "long", label: "Langzeit" }],
                    onChange: (v) => {
                      values.exposure = v;
                      sim.send("SetExposure", v);
                      if (v === "live" && TEMPI[tempoIndex] > 1) { tempoIndex = TEMPI.indexOf(1); sim.send("SetTimeScale", 1); }
                      buildTempo();
                      buildHud();
                    } }),
  };
  const rows = scenario.controls.map((c) => controls[c]());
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


// ---- readouts on the stage, notices from the simulation ----

const readout = {};

function buildHud() {
  hud.replaceChildren();
  for (const key of Object.keys(readout)) delete readout[key];
  const rows = [["alpha", "Alphaspuren"], ["electron", "Elektronen"], ["muon", "Myonen"]];
  if (scenario.id === "field") rows.push(["field", "Feld an der Quelle"]);
  if (values.exposure === "long") rows.push(["exposure", "Belichtet"]);
  rows.push(["pick", "Gemessen"]);
  for (const [key, label] of rows) {
    readout[key] = el("dd", {}, "–");
    hud.append(el("dt", { "data-key": key }, label), readout[key]);
  }
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);
const hide = (key, hidden) => {
  if (!readout[key]) return;
  readout[key].hidden = hidden;
  hud.querySelector(`dt[data-key="${key}"]`).hidden = hidden;
};
const perMinute = (n) => [`${num(n)} `, el("small", {}, "pro Minute")];
const EMITTERS = { am241: "Am-241", ra226: "Ra-226", rn222: "Rn-222", po218: "Po-218", po214: "Po-214", rn220: "Rn-220",
                   po216: "Po-216", sr90: "Sr-90", y90: "Y-90", pb214: "Pb-214", bi214: "Bi-214" };

function pickText(p) {
  const parts = [`${p.label} · ${num(p.lengthCm, 1)} cm`];
  if (p.kind === "alpha") parts.push(p.energyMeV >= 0 ? `${num(p.energyMeV, 2)} MeV aus der Reichweite` : "läuft aus der Schicht");
  else if (p.radiusCm > 0 && p.radiusCm < 100) parts.push(`r = ${num(p.radiusCm, 1)} cm · p = ${num(p.momentumMeV, 2)} MeV/c`);
  else if (p.radiusCm >= 100) parts.push("fast gerade");
  const from = EMITTERS[p.emitter] ? `aus ${EMITTERS[p.emitter]}` : p.kind === "muon" ? "aus der Höhenstrahlung" : "";
  const truth = p.kind === "muon" ? "" : `eingestellt ${num(p.trueEnergyMeV, p.trueEnergyMeV < 1 ? 3 : 2)} MeV`;
  return [parts.join(" · "), el("small", {}, ` ${[from, truth].filter(Boolean).join(", ")}`)];
}

sim.onMessage((m) => {
  if (m.type !== "state") return;
  set("alpha", ...perMinute(m.ratesPerMinute.alpha));
  set("electron", ...perMinute(m.ratesPerMinute.electron));
  set("muon", ...perMinute(m.ratesPerMinute.muon));
  set("field", `${num(Math.abs(m.field), 2)} T `, el("small", {}, m.field >= 0 ? "nach oben" : "nach unten"));
  const minutes = Math.floor(m.exposureTime / 60), seconds = Math.floor(m.exposureTime % 60);
  set("exposure", `${minutes}:${String(seconds).padStart(2, "0")} min`);
  hide("pick", !m.picked.valid);
  if (m.picked.valid) set("pick", ...pickText(m.picked));

  let message = "";
  if (m.sourceIn && !m.sourceActive && scenario.holder) message = "Die Quelle wird eingesetzt …";
  else if (m.lagging && !m.paused) {
    message = `Bild verlangsamt: Ihr Gerät schafft dieses Tempo nicht ganz (etwa ${tempoText(m.actualTimeScale)} statt ${tempoText(m.timeScale)}).`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
