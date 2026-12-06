// Hertzscher Dipol und Lecher-Leitung – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of DipoleBridge (unity-simulations/Assets/Dipole/Scripts) and
// reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, switchButton, chip, iconButton, button, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });
const vec = (symbol) => `<span class="vec">${symbol}</span>`;   // a vector: bold italic, no arrow (noir.css)
const cm = (metres, digits = 0) => `${num(100 * metres, digits)} cm`;
const mw = (milliwatts) => (milliwatts < 0.05 ? "dunkel" : `${num(milliwatts, milliwatts < 9.95 ? 1 : 0)} mW`);
// a large factor as "8,7 · 10⁸"
const SUPERSCRIPT = "⁰¹²³⁴⁵⁶⁷⁸⁹";
const power10 = (x) => {
  const e = Math.floor(Math.log10(x));
  const exponent = String(e).split("").map((d) => SUPERSCRIPT[+d]).join("");
  return `${num(x / 10 ** e, 1)} · 10${exponent}`;
};

// the Zeitlupe: the shown oscillations per second (the transmitter's are 434 million)
const CYCLES = [0.1, 0.2, 0.5, 1];
const cyclesText = (v) => `${num(v, v < 1 ? 1 : 0)} /s`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  eLines:  { color: "var(--paper)", name: "Feldlinien", title: "Die Feldlinien des elektrischen Feldes in der Ebene durch die Stäbe: je dichter, desto stärker das Feld" },
  glow:    { color: "var(--paper)", name: "Feldstärke", title: "Die Stärke des elektrischen Feldes als Leuchten (die Abnahme mit der Entfernung ausgeglichen)" },
  bField:  { color: "var(--yellow)", name: "Magnetfeld", title: "Das Magnetfeld steht senkrecht auf der Ebene: ⊙ auf Sie zu, ⊗ von Ihnen weg" },
  fronts:  { color: "var(--paper)", name: "Wellenfronten", title: "Die Wellenberge in der waagerechten Ebene durch den Sender (am besten von oben)" },
  pattern: { color: "var(--grey)", name: "Abstrahlcharakteristik", title: "Wie viel Leistung der Dipol in welche Richtung abstrahlt" },
  lecher:  { color: "var(--current)", name: "Spannung und Strom", title: "Spannung (weiß) und Strom (kupferfarben) längs der Leitung: jetzt und ihre Amplitude (gestrichelt)" },
};
const WITH_MASTER = ["labels"];                // no chip: the curves' symbols follow the master switch
const ALL_OFF = Object.fromEntries([...Object.keys(HELPERS), ...WITH_MASTER].map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state (DipolePreset); switchable: the toolbar's Einschalten / Ausschalten; top: the view
// from above (the wave fronts; not on the Lecher line, where there is no field to see from there); controls: the
// panel rows; helpers: the chips that can show something there; show: which are on; hud: the readouts; text: what to
// look at, one thing to try.

const SCENARIOS = [
  {
    id: "radiation",
    title: "Abstrahlung",
    preset: { tab: "radiation", antenna: "hertz", transmitter: "switchOn" },
    switchable: true,
    top: true,
    controls: ["antenna"],
    helpers: ["eLines", "bField", "glow", "fronts", "pattern"],
    show: { eLines: true },
    hud: "radiation",
    text: `
      <h2>Die Welle löst sich vom Dipol</h2>
      <p>Ein Sender lässt die Ladungen in einem Metallstab hin- und herschwingen. Gezeigt ist das elektrische Feld in
      einer senkrechten Ebene durch den Stab. Nahe am Dipol enden die Feldlinien auf seinen Ladungen und werden mit
      ihnen hin- und hergezogen: das Nahfeld. Etwa eine Viertelwellenlänge entfernt schnüren sie sich zu geschlossenen
      Schleifen ab, die mit Lichtgeschwindigkeit davonlaufen: das Fernfeld, eine elektromagnetische Welle. Ihr
      Magnetfeld umläuft den Stab in Kreisen; elektrisches und magnetisches Feld stehen senkrecht aufeinander und auf
      der Ausbreitungsrichtung. Längs der Stabachse strahlt der Dipol nicht.</p>
      <p>Der kurze Dipol ist viel kürzer als die Wellenlänge, mit Kugeln an den Enden wie bei Hertz 1887: das Bild
      aus dem Lehrbuch. Der λ/2-Dipol des Versuchs ist eine halbe Wellenlänge lang und strahlt etwas stärker zur
      Seite.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Neustart schaltet den Sender ein: Das Feld breitet sich
      vom Dipol aus, vor seiner Front ist keines. Dann ausschalten und der letzten Welle nachsehen. Die
      Abstrahlcharakteristik zeigt, in welche Richtung wie viel Leistung geht.</p>`,
  },
  {
    id: "polarisation",
    title: "Polarisation",
    preset: { tab: "polarisation", transmitter: "steady", receiverDistance: 0.7, receiverAngleDeg: 0 },
    switchable: true,
    top: true,
    controls: ["angle", "distance"],
    helpers: ["eLines", "bField", "fronts"],
    show: { eLines: true },
    hud: "polarisation",
    text: `
      <h2>Polarisation</h2>
      <p>Ein zweiter λ/2-Dipol mit einem Lämpchen in der Mitte empfängt die Welle. Ihr elektrisches Feld schwingt
      parallel zum Sendedipol, hier senkrecht: Die Welle ist linear polarisiert. Nur der Teil des Feldes längs des
      Empfängers treibt Strom durch die Lampe. Dreht man den Empfänger um die Verbindungslinie um den Winkel <i>α</i>,
      sinkt ihre Leistung mit cos²<i>α</i>; quer gestellt bleibt sie dunkel.</p>
      <p>Mit dem Abstand <i>r</i> nimmt das Fernfeld wie 1/<i>r</i> ab, die Leistung wie 1/<i>r</i>². Die Helligkeit
      eines Glühfadens fällt noch viel steiler als seine Leistung.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Den Empfänger in Schritten drehen und die Leistung mit
      cos²<i>α</i> vergleichen. Dann den Abstand verdoppeln: Die Leistung fällt auf etwa ein Viertel – ganz nahe am
      Sender noch nicht, dort wirkt noch das Nahfeld.</p>`,
  },
  {
    id: "standing",
    title: "Stehende Welle",
    preset: { tab: "standing", transmitter: "steady", reflector: true, reflectorDistance: 1.4, receiverDistance: 0.9 },
    switchable: true,
    top: true,
    controls: ["reflector", "reflectorDistance", "probe"],
    helpers: ["glow", "bField", "fronts"],
    show: { glow: true },
    hud: "standing",
    text: `
      <h2>Stehende Welle vor einem Spiegel</h2>
      <p>Hinter dem Empfänger steht eine Metallplatte. An ihrer Oberfläche muss das elektrische Feld längs der Platte
      verschwinden: Die Welle wird reflektiert und läuft der ankommenden mit umgekehrtem Vorzeichen entgegen. Beide
      überlagern sich zu einer stehenden Welle. In ihren Knoten, von der Platte aus alle λ/2, bleibt das elektrische
      Feld immer null; dazwischen schwingt es bis zu doppelt so stark wie die Welle allein, zuerst λ/4 vor der Platte.
      Das Magnetfeld hat seine Knoten genau dazwischen.</p>
      <p>Die Feldlinien zeichnet die Simulation hier nicht: Mit dem Spiegel ist das Feld nicht mehr rund um eine Achse
      gleich, und das einfache Verfahren für die Linien gilt nicht mehr. Stattdessen leuchtet die Feldstärke.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Den Empfänger langsam zur Platte schieben und die
      dunklen Stellen der Lampe suchen: Ihr Abstand ist eine halbe Wellenlänge. Ohne Spiegel läuft die Welle wieder
      einfach davon.</p>`,
  },
  {
    id: "lecher",
    title: "Lecher-Leitung",
    preset: { tab: "lecher", transmitter: "steady", lecherEnd: "short", barPosition: 0.69, lampPosition: 0.5 },
    switchable: false,
    top: false,
    controls: ["lecherEnd", "bar", "lamp"],
    helpers: ["lecher"],
    show: { lecher: true },
    hud: "lecher",
    text: `
      <h2>Lecher-Leitung</h2>
      <p>Zwei parallele Drähte führen die Welle, statt sie in den Raum abzustrahlen. Am Ende wird sie reflektiert – an
      einem Kurzschlussbügel ist dort die Spannung null, an einem offenen Ende der Strom – und überlagert sich mit der
      ankommenden zu einer stehenden Welle. Ein Lämpchen quer über den Drähten leuchtet, wo die Spannung groß ist, das
      Lämpchen im Bügel, wenn dort ein großer Strom fließt.</p>
      <p>Kräftig schwingt die Leitung nur in Resonanz: wenn der Bügel ein ganzes Vielfaches von λ/2 von der
      Koppelschleife entfernt ist. Der Abstand zweier Knoten ist λ/2; zusammen mit der Frequenz ergibt sich die
      Lichtgeschwindigkeit <span class="formula"><i>c</i> = <i>λ</i> <i>f</i></span>.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Den Bügel verschieben, bis sein Lämpchen hell
      leuchtet, und die Stellen am Lineal ablesen. Dann mit dem anderen Lämpchen die dunklen Stellen suchen und aus
      ihrem Abstand <i>c</i> ausrechnen.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[0];
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;                                       // the master switch over the chips
let paused = false;
let cyclesIndex = CYCLES.indexOf(0.5);
let topView = false;
let transmitterOn = true;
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
const topButton = document.getElementById("top-view");

const flags = () => (helpersOn ? { ...ALL_OFF, ...show, labels: true } : ALL_OFF);
const sendHelpers = () => sim.send("SetHelpers", flags());


function applyScenario(next) {
  scenario = next;
  values = { tab: "radiation", antenna: "halfwave", transmitter: "steady", receiverDistance: 0.8, receiverAngleDeg: 0,
             reflector: true, reflectorDistance: 1.4, lecherEnd: "short", barPosition: 0.69, lampPosition: 0.5,
             ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  transmitterOn = values.transmitter !== "off";
  sim.send("ApplyPreset", { ...values, cyclesPerSecond: CYCLES[cyclesIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  mainButton.hidden = !next.switchable;
  topButton.hidden = !next.top;
  if (!next.top && topView) setTop(false);                  // back to the front view (after the preset, which keeps "top")
  updateMain();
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
// the primary button: the transmitter on or off (the field follows at the speed of light)
const mainButton = button({ label: "Ausschalten", primary: true, onClick: () => {
  transmitterOn = !transmitterOn;
  sim.send("SetTransmitter", transmitterOn);
  updateMain();
}});
function updateMain() {
  mainButton.replaceChildren(transmitterOn ? "Ausschalten" : "Einschalten");
  mainButton.title = transmitterOn ? "Den Sender ausschalten" : "Den Sender einschalten";
}
const restartButton = iconButton({ icon: "restart", label: "Neustart", onClick: () => {
  sim.send("Restart");
  transmitterOn = true;
  updateMain();
}});
const cyclesSlider = slider({ label: "Zeitlupe", min: 0, max: CYCLES.length - 1, step: 1, value: cyclesIndex,
                              format: (i) => cyclesText(CYCLES[i]),
                              onInput: (i) => { cyclesIndex = i; sim.send("SetCyclesPerSecond", CYCLES[i]); } });
cyclesSlider.className = "speed";
cyclesSlider.querySelector("label").className = "label-caps";
cyclesSlider.title = "Gezeigte Schwingungen pro Sekunde (der Sender: 434 Millionen)";
toolbar.append(pauseButton, restartButton, mainButton, cyclesSlider);

const full = fullscreen(block, (on) => {
  const label = on ? "Vollbild beenden (Esc)" : "Vollbild";
  fullscreenButton.replaceChildren(icon(on ? "collapse" : "expand"));
  fullscreenButton.setAttribute("aria-label", label);
  fullscreenButton.title = label;
});
fullscreenButton.addEventListener("click", () => full.toggle());

// the view from above (the wave fronts in the equatorial plane), and back (also by a double-click on the stage)
function setTop(on) {
  topView = on;
  sim.send("SetView", topView ? "top" : "start");
  topButton.setAttribute("aria-pressed", topView);
  const label = topView ? "Zurück zur Ansicht von vorn" : "Von oben";
  topButton.setAttribute("aria-label", label);
  topButton.title = `${label} (Doppelklick)`;
}
const toggleTop = () => { if (scenario.top) setTop(!topView); };
topButton.addEventListener("click", toggleTop);
stage.querySelector("canvas").addEventListener("dblclick", toggleTop);


// ---- side panel (again on every scenario change) ----

function renderPanel() {
  const controls = {
    antenna: () => segmented({ label: "Dipol", value: values.antenna,
                               options: [{ value: "hertz", label: "Kurz (Hertz)" }, { value: "halfwave", label: "λ/2" }],
                               onChange: (v) => { values.antenna = v; sim.send("SetAntenna", v); } }),
    angle: () => slider({ label: "Drehung des Empfängers", min: 0, max: 180, step: 5, value: values.receiverAngleDeg,
                          format: (v) => `${num(v)}°`,
                          onInput: (v) => { values.receiverAngleDeg = v; sim.send("SetReceiverAngle", v); } }),
    distance: () => slider({ label: "Abstand", min: 0.3, max: 1.6, step: 0.05, value: values.receiverDistance,
                             format: (v) => cm(v),
                             onInput: (v) => { values.receiverDistance = v; sim.send("SetReceiverDistance", v); } }),
    reflector: () => switchButton({ label: "Spiegel", checked: values.reflector,
                                    onChange: (on) => { values.reflector = on; sim.send("SetReflector", on); } }),
    reflectorDistance: () => slider({ label: "Abstand des Spiegels", min: 0.8, max: 2, step: 0.05, value: values.reflectorDistance,
                                      format: (v) => cm(v),
                                      onInput: (v) => { values.reflectorDistance = v; sim.send("SetReflectorDistance", v); } }),
    // the receiver stops 5 cm before the plate (the simulation clamps it there too)
    probe: () => slider({ label: "Abstand des Empfängers", min: 0.3, max: 1.95, step: 0.01, value: values.receiverDistance,
                          format: (v) => cm(Math.min(v, values.reflector ? values.reflectorDistance - 0.05 : 1.6)),
                          onInput: (v) => { values.receiverDistance = v; sim.send("SetReceiverDistance", v); } }),
    lecherEnd: () => segmented({ label: "Ende der Leitung", value: values.lecherEnd,
                                 options: [{ value: "short", label: "Bügel" }, { value: "open", label: "Offen" }],
                                 onChange: (v) => { values.lecherEnd = v; sim.send("SetLecherEnd", v); renderPanel(); } }),
    bar: () => slider({ label: "Bügel", min: 0.05, max: 1.55, step: 0.005, value: values.barPosition,
                        format: (v) => cm(v, 1),
                        onInput: (v) => { values.barPosition = v; sim.send("SetBarPosition", v); } }),
    lamp: () => slider({ label: "Lämpchen", min: 0, max: 1.55, step: 0.005, value: values.lampPosition,
                         format: (v) => cm(v, 1),
                         onInput: (v) => { values.lampPosition = v; sim.send("SetLampPosition", v); } }),
  };
  const rows = scenario.controls.filter((c) => c !== "bar" || values.lecherEnd === "short");
  const experiment = section("Versuch", null, ...rows.map((c) => controls[c]()));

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


// ---- readouts on the stage (per tab) ----

const HUDS = {
  radiation: [["frequency", "Frequenz"], ["wavelength", "Wellenlänge"], ["slowdown", "Zeitlupe"], ["transmitter", "Sender", true]],
  polarisation: [["lamp", "Lampe"], ["angle", "Drehung"], ["distance", "Abstand"], ["wavelength", "Wellenlänge", true]],
  standing: [["lamp", "Lampe"], ["toPlate", "Bis zum Spiegel"], ["plate", "Spiegel"], ["wavelength", "Wellenlänge", true]],
  lecher: [["voltageLamp", "Lämpchen"], ["barLamp", "Bügel"], ["frequency", "Frequenz"]],
};
const readout = {};

function buildHud() {
  hud.replaceChildren();
  for (const key of Object.keys(readout)) delete readout[key];
  for (const [key, label, wideOnly] of HUDS[scenario.hud]) {
    const cls = wideOnly ? "wide-only" : null;
    readout[key] = el("dd", { class: cls }, "–");
    hud.append(el("dt", { class: cls }, label), readout[key]);
  }
  if (lastState) showState(lastState);
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);
const small = (text) => (text ? el("small", {}, text) : "");
const inLambda = (metres, lambda) => `${num(metres / lambda, 2)} λ`;

function showState(m) {
  const lambda = m.wavelength;
  set("frequency", `${num(m.frequencyMHz)} MHz`);
  set("wavelength", cm(lambda, 1));
  set("slowdown", `${power10(m.slowdown)}-fach`);
  set("transmitter", m.transmitterOn ? (m.transmitterLevel < 0.99 ? "schaltet ein" : "an") : (m.transmitterLevel > 0.01 ? "schaltet aus" : "aus"));

  switch (scenario.hud) {
    case "polarisation": {
      const share = m.receiverPowerParallel > 1e-6 ? m.receiverPower / m.receiverPowerParallel : 0;
      set("lamp", `${mw(m.receiverPower)} `, small(m.receiverAngleDeg > 0.5 && m.receiverPower >= 0.05 ? `${num(100 * share)} % von parallel` : ""));
      const c = Math.cos(m.receiverAngleDeg * Math.PI / 180);
      set("angle", `${num(m.receiverAngleDeg)}° `, small(`cos² = ${num(c * c, 2)}`));
      set("distance", `${cm(m.receiverDistance)} `, small(inLambda(m.receiverDistance, lambda)));
      break;
    }
    case "standing":
      set("lamp", mw(m.receiverPower));
      set("toPlate", m.reflector ? `${cm(m.receiverToPlate)} ` : "–", m.reflector ? small(inLambda(m.receiverToPlate, lambda)) : "");
      set("plate", m.reflector ? `${cm(m.reflectorDistance)} vom Sender` : "entfernt");
      break;
    case "lecher":
      set("voltageLamp", `${mw(m.voltageLampPower)} `, small(`bei ${cm(m.lampPosition, 1)}`));
      set("barLamp", m.lecherEnd === "short" ? `${mw(m.barLampPower)} ` : "offenes Ende",
          m.lecherEnd === "short" ? small(`bei ${cm(m.barPosition, 1)}`) : "");
      break;
  }
}

sim.onMessage((m) => {
  if (m.type !== "state") return;
  lastState = m;
  if (m.transmitterOn !== transmitterOn) {
    transmitterOn = m.transmitterOn;
    updateMain();
  }
  showState(m);
  notice.hidden = true;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
