// Seifenhaut und Newtonsche Ringe – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of ThinFilmBridge (unity-simulations/Assets/ThinFilm/Scripts)
// and reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, chip, iconButton, button, icon, section, el, switchButton,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });

// Tempo in 1-2-5 steps (the controller's own factor, not Unity's time scale); only the soap film runs in time
const TEMPI = [0.1, 0.2, 0.5, 1, 2, 5, 10];
const tempoText = (v) => `${num(v, v < 1 ? 1 : 0)} ×`;
const nmText = (nm) => (nm >= 10000 ? `${num(nm / 1000, 1)} µm` : nm >= 1000 ? `${num(nm / 1000, 2)} µm` : `${num(nm)} nm`);
// a factor as "2000" or "12 500" (a thin space from five digits)
const factor = (n) => (n < 10000 ? String(Math.round(n)) : Math.round(n).toLocaleString("de-DE").replace(/\./g, "\u2009"));
const clock = (s) => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, "0")} min`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  thickness: { color: "var(--paper)", name: "Dicke", title: "Der Bildschirm rechts zeigt die Dicke der Schicht entlang des Objekts, darunter die Farbe jeder Dicke" },
  spectrum:  { color: "var(--paper)", name: "Spektrum", title: "Am gemessenen Punkt: welcher Anteil jeder Wellenlänge zurückgeworfen wird; die Lücken sind die ausgelöschten Farben" },
  ruler:     { color: "var(--paper)", name: "Maßstab", title: "Millimeter auf dem Glas" },
  rays:      { color: "var(--paper)", name: "Strahlen", title: "Ein Schnitt durch die Schicht am gemessenen Punkt: die beiden reflektierten Strahlen und wo die Phase springt" },
};
const ALL_OFF = Object.fromEntries(Object.keys(HELPERS).map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state; controls: its controls; helpers: the chips that can show something there; show:
// which are on; timed: the soap film runs in time (Tempo, Neue Haut, Anstechen); text: what to look at, one thing to try.

const BASE = { light: "white", wavelength: 589, screws: [0, 0, 0], gap: "air", spacer: "hair", spacerUm: 70, burstSlowMotion: true };

const SCENARIOS = [
  {
    id: "soap",
    title: "Seifenhaut",
    preset: { tab: "soap", filmAge: 30 },
    controls: ["lightSoap", "burst"],
    helpers: ["thickness", "spectrum", "rays"],
    show: { thickness: true },
    timed: true,
    text: `
      <h2>Farben aus zwei Reflexionen</h2>
      <p>Licht wird an der Vorder- und an der Rückseite der Haut reflektiert. Der zweite Strahl hat die Haut zweimal
      durchquert; je nach ihrer Dicke verstärken sich die beiden Strahlen für manche Farben und löschen sich für andere
      aus. Was übrig bleibt, ist die Farbe, die man sieht – sie verrät die Dicke auf wenige Nanometer.</p>
      <p>Die Haut fließt nach unten ab und wird oben dünner: Die Farbbänder sinken und werden breiter. Ist sie viel dünner
      als die Wellenlänge, löschen sich alle Farben aus, denn an der Vorderseite springt die Phase um eine halbe
      Wellenlänge, an der Rückseite nicht. Oben entsteht so ein schwarzer Film, nur etwa 30 Nanometer dick. Unten ist die
      Haut einige Mikrometer dick; dort überlagern sich so viele Ordnungen, dass sie wieder weiß erscheint.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Natriumlicht wählen: Statt der Farben erscheinen
      schwarze und gelbe Streifen, bis weit nach unten. Ein Doppelklick auf ein Band zeigt seine Dicke und im Spektrum,
      welche Farben dort fehlen.</p>`,
  },
  {
    id: "newton",
    title: "Newtonsche Ringe",
    preset: { tab: "newton" },
    controls: ["light", "wavelength", "screwA", "screwB", "screwC", "gap"],
    helpers: ["thickness", "spectrum", "ruler", "rays"],
    show: { thickness: true },
    timed: false,
    text: `
      <h2>Ringe um den Berührpunkt</h2>
      <p>Eine leicht gewölbte Glasfläche liegt auf einer ebenen. Die Luftschicht dazwischen wächst vom Berührpunkt nach
      außen quadratisch an, und Ringe gleicher Dicke zeigen gleiche Farbe. Im Natriumlicht liegen die dunklen Ringe bei
      r = √(m λ R): Ihr Radius wächst mit der Wurzel aus der Ordnung m, nach außen rücken sie zusammen. Mit dem Filter
      lässt sich die Wellenlänge verändern – die Ringe wachsen mit √λ.</p>
      <p>Die Farben sind blasser als bei der Seifenhaut: Die beiden Außenflächen der Gläser spiegeln je etwa vier Prozent
      des Lichts, ganz gleich, wie dick die Luftschicht ist, und hellen alles auf. Wo Glas Glas berührt, ist keine Schicht
      und nichts wird reflektiert: der schwarze Fleck in der Mitte.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Alle drei Schrauben langsam anziehen: Mit jeder halben
      Wellenlänge, um die sich die Gläser nähern, quillt ein Ring aus der Mitte, und der schwarze Fleck wächst, wie
      Hertz es für sich berührende Kugeln berechnet hat. Eine Schraube allein schiebt die Mitte zu ihr hin.</p>`,
  },
  {
    id: "wedge",
    title: "Keil",
    preset: { tab: "wedge" },
    controls: ["light", "wavelength", "spacer", "spacerUm", "gap"],
    helpers: ["thickness", "spectrum", "ruler", "rays"],
    show: { ruler: true },
    timed: false,
    text: `
      <h2>Ein Haar messen</h2>
      <p>Zwei Objektträger berühren sich an einem Ende, am anderen liegt ein Haar dazwischen. Die Luftschicht wird
      gleichmäßig dicker, und die Streifen gleicher Dicke liegen parallel zur Kante, an der sich die Gläser berühren, alle
      gleich weit voneinander. Von einem dunklen Streifen zum nächsten wächst die Schicht um eine halbe Wellenlänge. Aus
      dem Streifenabstand Δx und dem Abstand L bis zum Haar folgt seine Dicke: D = λ L / (2 Δx).</p>
      <p>Im weißen Licht sind nur die ersten Streifen an der Kante farbig; dahinter überlagern sich die Ordnungen zu Weiß.
      Im Natriumlicht reichen die Streifen über das ganze Glas.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Natriumlicht wählen, die Streifen heranholen und mit
      dem Maßstab auf zehn Millimetern zählen. Mit Wasser im Spalt rücken sie enger zusammen, um den Faktor 1,33.</p>`,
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
let lastState = null;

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


function applyScenario(next) {
  scenario = next;
  values = { ...BASE, ...next.preset, screws: [0, 0, 0] };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  tempoIndex = TEMPI.indexOf(1);
  setTempo(tempoIndex, false);
  sim.send("ApplyPreset", { ...values, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  newFilmButton.hidden = !next.timed;
  pierceButton.hidden = !next.timed;
  tempoSlider.style.display = next.timed ? "" : "none";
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
const newFilmButton = button({ label: "Neue Haut", primary: true, onClick: () => sim.send("NewFilm") });
newFilmButton.title = "Den Ring in die Seifenlösung tauchen und mit einer neuen Haut herausziehen";
const pierceButton = button({ label: "Anstechen", onClick: () => sim.send("Pierce") });
pierceButton.title = "Mit einer Nadel von der Seite in die Haut stechen";
const tempoSlider = slider({ label: "Tempo", min: 0, max: TEMPI.length - 1, step: 1, value: tempoIndex,
                             format: (i) => tempoText(TEMPI[i]), onInput: (i) => setTempo(i, true) });
tempoSlider.className = "speed";
tempoSlider.querySelector("label").className = "label-caps";
tempoSlider.title = "Tempo: 1 = Echtzeit, darüber Zeitraffer";
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart: eine neue Haut, die Schrauben gelöst", onClick: () => {
    if (scenario.id === "newton") { values.screws = [0, 0, 0]; renderPanel(); }
    sim.send("Restart");
  } }),
  newFilmButton,
  pierceButton,
  tempoSlider);

function setTempo(index, send) {
  tempoIndex = Math.max(0, Math.min(index, TEMPI.length - 1));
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

// the close view of the tab's object, and back
function setCloseView(on, send = true) {
  closeView = on;
  if (send) sim.send("SetView", on ? "close" : "start");
  closeButton.setAttribute("aria-pressed", on);
  const label = on ? "Zurück zum ganzen Versuch" : "Heranholen";
  closeButton.setAttribute("aria-label", label);
  closeButton.title = label;
}
closeButton.addEventListener("click", () => setCloseView(!closeView));
// a double-click measures the film under the pointer (or ends the measurement; on the monitor: brings it close)
stage.querySelector("canvas").addEventListener("dblclick", (e) => {
  const r = e.currentTarget.getBoundingClientRect();
  sim.send("PickAt", { x: (e.clientX - r.left) / r.width, y: 1 - (e.clientY - r.top) / r.height });
});


// ---- side panel (again on every scenario change, and when the light changes) ----

function renderPanel() {
  const screw = (i, name) => slider({ label: `Schraube ${name}`, min: 0, max: 1, step: 0.01, value: values.screws[i],
    format: (v) => `${num(v, 2)} U.`,
    onInput: (v) => { values.screws[i] = v; sim.send("SetScrews", { a: values.screws[0], b: values.screws[1], c: values.screws[2] }); } });
  const lightOptions = [{ value: "white", label: "Weiß" }, { value: "sodium", label: "Natrium" }, { value: "filter", label: "Filter" }];
  const setLight = (v) => {
    values.light = v;
    sim.send("SetLight", v);
    if (v === "filter") sim.send("SetWavelength", values.wavelength);
    renderPanel();
    buildHud();
  };
  const controls = {
    lightSoap: () => segmented({ label: "Licht", value: values.light, options: lightOptions.slice(0, 2), onChange: setLight }),
    light: () => segmented({ label: "Licht", value: values.light, options: lightOptions, onChange: setLight }),
    wavelength: () => values.light !== "filter" ? null
      : slider({ label: "Wellenlänge", min: 400, max: 700, step: 5, value: values.wavelength, format: (v) => `${num(v)} nm`,
                 onInput: (v) => { values.wavelength = v; sim.send("SetWavelength", v); } }),
    burst: () => segmented({ label: "Zeitlupe beim Platzen", value: values.burstSlowMotion ? "on" : "off",
                 options: [{ value: "on", label: "An" }, { value: "off", label: "Aus" }],
                 onChange: (v) => { values.burstSlowMotion = v === "on"; sim.send("SetBurstSlowMotion", values.burstSlowMotion); } }),
    screwA: () => screw(0, "A"),
    screwB: () => screw(1, "B"),
    screwC: () => screw(2, "C"),
    gap: () => segmented({ label: "Spalt", value: values.gap,
               options: [{ value: "air", label: "Luft" }, { value: "water", label: "Wasser" }],
               onChange: (v) => { values.gap = v; sim.send("SetGap", v); } }),
    spacer: () => segmented({ label: "Abstandhalter", value: values.spacer,
                  options: [{ value: "hair", label: "Haar" }, { value: "paper", label: "Papier" }],
                  onChange: (v) => {
                    values.spacer = v;
                    values.spacerUm = v === "paper" ? 100 : 70;
                    sim.send("SetSpacer", { spacer: v, spacerUm: values.spacerUm });
                    renderPanel();
                  } }),
    spacerUm: () => slider({ label: values.spacer === "paper" ? "Dicke des Papiers" : "Dicke des Haars", min: 10, max: 150, step: 1,
                    value: values.spacerUm, format: (v) => `${num(v)} µm`,
                    onInput: (v) => { values.spacerUm = v; sim.send("SetSpacer", { spacer: values.spacer, spacerUm: v }); } }),
  };
  const rows = scenario.controls.map((c) => controls[c]()).filter(Boolean);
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
  const rows = {
    soap: [["age", "Alter der Haut"], ["top", "Dicke oben"], ["bottom", "Dicke unten"], ["black", "Schwarzer Film"], ["burst", "Geplatzt"]],
    newton: [["force", "Andruck"], ["contact", "Mitte"], ["offset", "Mitte verschoben"], ["ring", "1. dunkler Ring"]],
    wedge: [["spacing", "Streifenabstand"], ["spacer", values.spacer === "paper" ? "Papier" : "Haar"], ["fringes", "Streifen"]],
  }[scenario.id];
  rows.push(["pick", "Gemessen"]);
  for (const [key, label] of rows) {
    readout[key] = el("dd", {}, "–");
    hud.append(el("dt", { "data-key": key }, label), readout[key]);
  }
  if (lastState) update(lastState);
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);
const hide = (key, hidden) => {
  if (!readout[key]) return;
  readout[key].hidden = hidden;
  hud.querySelector(`dt[data-key="${key}"]`).hidden = hidden;
};

function update(m) {
  if (m.tab === "soap") {
    const f = m.film;
    const shown = f.topNm >= 0;
    set("age", shown ? clock(f.ageS) : "–");
    set("top", shown ? nmText(f.topNm) : "–");
    set("bottom", shown ? nmText(f.bottomNm) : "–");
    set("black", f.blackDepthMm > 0 ? `${num(f.blackDepthMm)} mm ` : "noch keiner", f.blackDepthMm > 0 ? el("small", {}, "von oben") : "");
    hide("black", !shown);
    hide("burst", !f.burst.valid);
    if (f.burst.valid) set("burst", `nach ${clock(f.burst.atS)}`);
    pierceButton.disabled = f.stage !== "film";
  } else if (m.tab === "newton") {
    const n = m.newton;
    set("force", `${num(n.forceN, 1)} N`);
    if (n.contact) set("contact", `Kontakt, Ø ${num(2 * n.contactRadiusMm, 2)} mm `, el("small", {}, `abgeplattet um ${num(n.approachNm)} nm`));
    else set("contact", `Spalt ${num(n.centreGapNm)} nm `, el("small", {}, "ein Staubkorn"));
    set("offset", `${num(n.contactOffsetMm, 1)} mm`);
    hide("offset", n.contactOffsetMm < 0.05);
    set("ring", `r = ${num(n.firstRingMm, 2)} mm `, el("small", {}, "im Natriumlicht, √(λR)"));
  } else if (m.tab === "wedge") {
    const w = m.wedge;
    set("spacing", `${num(w.spacingMm, 2)} mm `, el("small", {}, `bei ${num(w.spacingWavelength)} nm`));
    set("spacer", `${num(w.spacerUm)} µm`);
    set("fringes", `${num(w.fringes)} `, el("small", {}, "über die Länge des Glases"));
  }
  const p = m.picked;
  hide("pick", !p.valid);
  if (p.valid) set("pick", `${nmText(p.thicknessNm)} `, el("small", {}, `Gangunterschied ${num(p.order, 2)} λ bei 589 nm`));
}

sim.onMessage((m) => {
  if (m.type !== "state") return;
  lastState = m;
  if (m.tab !== scenario.id) return;                        // a preset on its way
  update(m);

  let message = "";
  if (m.tab === "soap") {
    const f = m.film;
    if (f.stage === "dipping") message = "Der Ring wird in die Seifenlösung getaucht …";
    else if (f.stage === "piercing") message = "Die Nadel sticht in die Haut …";
    else if (f.stage === "bursting" && f.burst.slowdown > 1) message = `Die Haut platzt – ${factor(f.burst.slowdown)}-fach verlangsamt.`;
    else if (f.stage === "burst") message = `Geplatzt nach ${clock(f.burst.atS)}. „Neue Haut“ zieht eine neue.`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
