// Elektromotor und Generator – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of MotorBridge (unity-simulations/Assets/Motor/Scripts) and
// reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, switchButton, chip, iconButton, button, soundButton, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });
const vec = (symbol) => `<span class="vec">${symbol}</span>`;   // a vector: bold italic, no arrow (noir.css)
// amperes and volts, below 1 in milli
const unit = (value, base) => {
  const a = Math.abs(value);
  if (a < 0.9995) return `${num(1000 * value, a < 0.01 ? 1 : 0)} m${base}`;
  return `${num(value, a < 9.995 ? 2 : 1)} ${base}`;
};
const watt = (w) => `${num(w, Math.abs(w) < 9.95 ? 1 : 0)} W`;
const rpmText = (rpm) => `${num(Math.abs(Math.round(rpm)))} U/min`;

// Tempo: slow motion down to a hundredth (the commutator at work, the needle swinging), real time at most
const TEMPI = [0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1];
const tempoText = (v) => `${num(v, v < 0.1 ? 2 : v < 1 ? 1 : 0)} ×`;


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  current: { color: "var(--current)", name: "Strom", title: "Punkte in Stromrichtung, umso dichter, je stärker der Strom" },
  forces:  { color: "var(--vec-force)", name: "Kräfte", title: "Die Kräfte auf die Spulenseiten und das Drehmoment, an der Schaukel die Kraft auf den Stab" },
  field:   { color: "var(--yellow)", name: "Magnetfeld", title: "Feldlinien und die Richtung des Feldes" },
  strobe:  { color: "var(--paper)", name: "Stroboskop", title: "Stroboskop: lässt den Anker stillstehen (ab etwa 90 U/min)" },
};
const WITH_MASTER = ["labels"];                // no chip: the arrows' symbols follow the master switch
const ALL_OFF = Object.fromEntries([...Object.keys(HELPERS), ...WITH_MASTER].map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state (MotorPreset); main: what the toolbar's primary button switches (the supply or the
// drive); tempo: the Tempo the tab starts with; controls: its panel rows; helpers: the chips that can show something
// there; show: which are on; hud: the readouts; text: what to look at, one thing to try.

const SCENARIOS = [
  {
    id: "swing",
    title: "Leiterschaukel",
    preset: { apparatus: "swing", circuit: "supply", current: 3, switchOn: false },
    main: "supply",
    tempo: 1,
    controls: ["circuit", "current", "reversed", "flipped"],
    helpers: ["current", "forces", "field"],
    show: { forces: true },
    hud: "swing",
    text: `
      <h2>Kraft auf einen Leiter im Magnetfeld</h2>
      <p>Ein Kupferstab hängt zwischen den Polen eines Hufeisenmagneten. Fließt Strom durch ihn, schwingt er zur Seite –
      in den Magneten hinein oder aus ihm heraus – und bleibt schräg hängen. Die Kraft steht senkrecht auf dem Strom und
      auf dem Feld und wächst mit beiden: <span class="formula"><i>F</i> = <i>I</i> <i>ℓ</i> <i>B</i></span>, mit der
      Länge <i>ℓ</i> des Stabs im Feld.</p>
      <p>Umpolen kehrt die Kraft um, den Magneten umdrehen ebenso; beides zusammen lässt sie, wie sie war. Umgekehrt
      geht es auch: Mit dem Messgerät statt des Netzgeräts im Kreis zeigt die angestoßene Schaukel eine kleine
      Spannung, der bewegte Stab wird zum Generator. Im Kurzschluss fließt dabei Strom, und die Schaukel kommt schnell
      zur Ruhe: Der induzierte Strom bremst die Bewegung, durch die er entsteht (lenzsche Regel).</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Einschalten, dann den Strom halbieren: Die Kraft
      halbiert sich. Danach „Messgerät“ wählen, die Schaukel anstoßen und mit „Kurzschluss“ vergleichen.</p>`,
  },
  {
    id: "motor",
    title: "Gleichstrommotor",
    preset: { apparatus: "machine", circuit: "supply", rings: "commutator", field: "radial", voltage: 12, switchOn: false,
              brake: true, load: 0 },
    main: "supply",
    tempo: 0.1,
    controls: ["voltage", "load"],
    helpers: ["current", "forces", "field", "strobe"],
    show: { forces: true },
    hud: "motor",
    text: `
      <h2>Der Kommutator hält den Motor in Gang</h2>
      <p>Im Feld des Magneten sitzt eine Spule auf einem Eisenanker. Auf ihre beiden Seiten wirken entgegengesetzte
      Kräfte, zusammen ein Drehmoment ${vec("D")}. Nach einer halben Umdrehung würde es die Spule zurückdrehen – wäre da
      nicht der Kommutator: zwei Kupferhälften auf der Welle, auf denen Kohlebürsten schleifen. Er polt den Strom in der
      Spule bei jeder halben Umdrehung um. In den Zuleitungen fließt Gleichstrom, in der Spule Wechselstrom.</p>
      <p>Dreht sich die Spule, wird in ihr eine Spannung induziert, die der angelegten entgegenwirkt: die
      Gegenspannung. Ohne Last läuft der Motor so schnell, dass sie die angelegte fast ausgleicht, und der Strom bleibt
      klein. Unter Last sinkt die Drehzahl, mit ihr die Gegenspannung, und der Strom steigt. Wo die Bürsten auf die
      Lücke des Kommutators treffen, reißt der Strom ab und es funkt.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Einschalten: Beim Anlaufen ist der Strom groß, dann
      fällt er. Danach die Last erhöhen. Mit dem Stroboskop scheint der Anker zu stehen, die Kräfte lassen sich in
      Ruhe ansehen.</p>`,
  },
  {
    id: "generator",
    title: "Generator",
    preset: { apparatus: "machine", circuit: "lamp", rings: "slip", field: "radial", drive: true, driveOn: false, driveRpm: 600 },
    main: "drive",
    tempo: 1,
    controls: ["driveRpm", "rings", "field", "lamp"],
    helpers: ["current", "forces", "field", "strobe"],
    show: {},
    hud: "generator",
    text: `
      <h2>Bewegung erzeugt Spannung</h2>
      <p>Jetzt treibt ein Motor die Maschine über einen Riemen an. Die Spule dreht sich im Feld, der magnetische Fluss
      durch sie ändert sich ständig, und es wird eine Spannung induziert. Über Schleifringe kommt sie als
      Wechselspannung heraus, über den Kommutator gleichgerichtet, als pulsierende Gleichspannung.</p>
      <p>Die Form der Kurve auf dem Oszilloskop hängt am Feld: Zwischen flachen Polen ist es homogen, die Spannung
      verläuft sinusförmig. Zwischen den gewölbten Polschuhen steht das Feld radial, die Spannung bleibt fast eine
      halbe Umdrehung lang gleich und kehrt sich erst in der Lücke zwischen den Polen um. Brennt die Lampe, fließt
      Strom, und auf die Spule wirkt eine Kraft gegen die Drehung: Der Antrieb muss mehr leisten.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Bei laufender Maschine die Lampe aus- und
      einschalten und auf die Leistung des Antriebs achten. Mit kleiner Drehzahl und Zeitlupe pendeln die Nadeln des
      Messgeräts im Takt der Umdrehungen.</p>`,
  },
  {
    id: "both",
    title: "Motor und Generator",
    preset: { apparatus: "machine", circuit: "supply", rings: "commutator", field: "radial", voltage: 12, switchOn: true,
              settle: true, drive: true, driveOn: false, driveRpm: 900 },
    main: "supply",
    tempo: 1,
    controls: ["voltage", "belt", "driveRpmBoth"],
    helpers: ["current", "forces", "field", "strobe"],
    show: {},
    hud: "both",
    text: `
      <h2>Eine Maschine, zwei Richtungen</h2>
      <p>Der Motor läuft am Netzgerät, ohne Last mit etwa 600 U/min. Legt man den Riemen auf und treibt ihn schneller an,
      als er von selbst liefe, wird die Gegenspannung größer als die angelegte Spannung. Der Strom kehrt sich um: Die
      Maschine arbeitet als Generator und schickt Energie zurück ins Netzgerät. Die Kräfte auf die Spule zeigen es
      auch: Im Leerlauf sind sie zu klein, um sie zu zeichnen; als Generator bremst das Drehmoment die Drehung.</p>
      <p>Motor und Generator sind dieselbe Maschine. Ob sie elektrische Energie in Bewegung umsetzt oder Bewegung in
      elektrische Energie, entscheidet nur, ob sie langsamer oder schneller läuft als im Leerlauf. Elektroautos und
      Straßenbahnen bremsen so und laden dabei ihre Batterie oder speisen ins Netz zurück.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Den Riemen auflegen und die Drehzahl des Antriebs von
      400 U/min langsam erhöhen: Strom und Leistung des Netzgeräts wechseln das Vorzeichen.</p>`,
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
const isSwing = () => scenario.preset.apparatus === "swing";


function applyScenario(next) {
  scenario = next;
  values = { apparatus: "machine", circuit: "supply", rings: "commutator", field: "radial", switchOn: false, voltage: 12,
             current: 3, reversed: false, flipped: false, brake: false, load: 0, drive: false, driveOn: false,
             driveRpm: 600, settle: false, ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  setTempo(TEMPI.indexOf(next.tempo), false);
  sim.send("ApplyPreset", { ...values, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  pushButton.hidden = !isSwing();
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
// the primary button: the supply's output (Einschalten | Ausschalten), on the generator the drive
const mainButton = button({ label: "Einschalten", primary: true, onClick: () => {
  if (scenario.main === "drive") {
    values.driveOn = !values.driveOn;
    sim.send("SetDrive", values.driveOn);
  } else {
    values.switchOn = !values.switchOn;
    sim.send("SetSwitch", values.switchOn);
  }
  updateMain();
}});
function updateMain() {
  const drive = scenario.main === "drive";
  const on = drive ? values.driveOn : values.switchOn;
  mainButton.replaceChildren(drive ? (on ? "Antrieb aus" : "Antrieb ein") : (on ? "Ausschalten" : "Einschalten"));
  mainButton.title = drive ? (on ? "Den Antriebsmotor ausschalten" : "Den Antriebsmotor einschalten")
                           : (on ? "Das Netzgerät ausschalten" : "Das Netzgerät einschalten");
  mainButton.hidden = !drive && values.circuit !== "supply";
}
const pushButton = button({ label: "Anstoßen", onClick: () => sim.send("Push") });
pushButton.title = "Die Schaukel aus dem Magneten heraus anstoßen";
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
  mainButton,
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
  sim.send("SetView", scopeView ? "scope" : "start");
  scopeButton.setAttribute("aria-pressed", scopeView);
  const label = scopeView ? "Zurück zum Versuch" : "Bildschirm heranholen";
  scopeButton.setAttribute("aria-label", label);
  scopeButton.title = `${label} (Doppelklick)`;
}
scopeButton.addEventListener("click", toggleScope);
stage.querySelector("canvas").addEventListener("dblclick", toggleScope);


// ---- side panel (again on every scenario change) ----

function renderPanel() {
  const controls = {
    circuit: () => segmented({ label: "Im Stromkreis", value: values.circuit,
                               options: [{ value: "supply", label: "Netzgerät" }, { value: "open", label: "Messgerät" },
                                         { value: "short", label: "Kurzschluss" }],
                               onChange: (v) => { values.circuit = v; sim.send("SetCircuit", v); updateMain(); } }),
    current: () => slider({ label: "Stromstärke", min: 0, max: 5, step: 0.1, value: values.current,
                            format: (v) => `${num(v, 1)} A`,
                            onInput: (v) => { values.current = v; sim.send("SetCurrent", v); } }),
    reversed: () => switchButton({ label: "Umpolen", checked: values.reversed,
                                   onChange: (on) => { values.reversed = on; sim.send("SetReversed", on); } }),
    flipped: () => switchButton({ label: "Magnet umdrehen", checked: values.flipped,
                                  onChange: (on) => { values.flipped = on; sim.send("SetFlipped", on); } }),
    voltage: () => slider({ label: "Spannung", min: 0, max: 12, step: 0.5, value: values.voltage,
                            format: (v) => `${num(v, 1)} V`,
                            onInput: (v) => { values.voltage = v; sim.send("SetVoltage", v); } }),
    load: () => slider({ label: "Last (Bremsmoment)", min: 0, max: 0.3, step: 0.01, value: values.load,
                         format: (v) => `${num(v, 2)} N·m`,
                         onInput: (v) => { values.load = v; sim.send("SetLoad", v); } }),
    driveRpm: () => slider({ label: "Antrieb", min: 0, max: 800, step: 10, value: values.driveRpm,
                             format: (v) => `${num(v)} U/min`,
                             onInput: (v) => { values.driveRpm = v; sim.send("SetDriveRpm", v); } }),
    driveRpmBoth: () => slider({ label: "Antrieb", min: 0, max: 1200, step: 10, value: values.driveRpm,
                                 format: (v) => `${num(v)} U/min`,
                                 onInput: (v) => { values.driveRpm = v; sim.send("SetDriveRpm", v); } }),
    rings: () => segmented({ label: "Abnahme", value: values.rings,
                             options: [{ value: "slip", label: "Schleifringe" }, { value: "commutator", label: "Kommutator" }],
                             onChange: (v) => { values.rings = v; sim.send("SetRings", v); } }),
    field: () => segmented({ label: "Feld", value: values.field,
                             options: [{ value: "radial", label: "Polschuhe" }, { value: "uniform", label: "Flache Pole" }],
                             onChange: (v) => { values.field = v; sim.send("SetField", v); } }),
    lamp: () => switchButton({ label: "Lampe", checked: values.circuit === "lamp",
                               onChange: (on) => { values.circuit = on ? "lamp" : "open"; sim.send("SetCircuit", values.circuit); } }),
    belt: () => segmented({ label: "Riemen", value: values.driveOn ? "on" : "off",
                            options: [{ value: "off", label: "Ab" }, { value: "on", label: "Aufgelegt" }],
                            onChange: (v) => { values.driveOn = v === "on"; sim.send("SetDrive", values.driveOn); } }),
  };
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


// ---- readouts on the stage (per tab), notices from the simulation ----

const HUDS = {
  swing: [["current", "Strom"], ["force", "Kraft"], ["angle", "Auslenkung"], ["emf", "Induziert", true]],
  motor: [["voltage", "Spannung"], ["current", "Strom"], ["rpm", "Drehzahl"], ["emf", "Gegenspannung", true], ["power", "Leistung"]],
  generator: [["rpm", "Drehzahl"], ["voltage", "Spannung"], ["current", "Strom", true], ["lamp", "Lampe"], ["drive", "Antrieb"]],
  both: [["rpm", "Drehzahl"], ["current", "Strom"], ["source", "Netzgerät"], ["drive", "Antrieb"], ["emf", "Gegenspannung", true]],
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
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);
const small = (text) => (text ? el("small", {}, text) : "");

sim.onMessage((m) => {
  if (m.type !== "state") return;
  if (m.switchOn !== values.switchOn || m.driveOn !== values.driveOn) {
    values.switchOn = m.switchOn;
    values.driveOn = m.driveOn;
    updateMain();
  }
  // the armature is drawn slower than it runs when the frames can't keep up (the readouts stay true)
  set("rpm", `${rpmText(m.rpm)} `, small([m.rpm < -1 ? "rückwärts" : "", m.displaySlowed ? "Bild verlangsamt" : ""].filter(Boolean).join(" · ")));

  switch (scenario.hud) {
    case "swing": {
      set("current", unit(m.current, "A"));
      const f = m.swingForceMn;
      set("force", `${num(Math.abs(f), Math.abs(f) < 9.95 ? 1 : 0)} mN `,
          small(Math.abs(f) < 0.05 ? "" : f > 0 ? "in den Magneten" : "aus dem Magneten"));
      set("angle", `${num(Math.abs(m.swingAngleDeg), 1)}° `, small(Math.abs(m.swingAngleDeg) < 0.05 ? "" : m.swingAngleDeg > 0 ? "hinein" : "heraus"));
      set("emf", `${num(m.swingEmfMv, 2)} mV`);
      break;
    }
    case "motor":
      set("voltage", `${num(m.voltageMean, 1)} V`);
      set("current", unit(m.currentMean, "A"));
      set("emf", `${num(m.emf, 1)} V`);
      set("power", watt(m.mechanicalPower), " ", small(`aufgenommen ${watt(m.electricalPower)}`));
      break;
    case "generator": {
      const rms = values.rings === "slip";
      set("voltage", `${num(Math.abs(rms ? m.voltageRms : m.voltageMean), 1)} V `, small(rms ? "effektiv" : "Mittelwert"));
      set("current", unit(Math.abs(rms ? m.currentRms : m.currentMean), "A"), " ", small(rms ? "effektiv" : "Mittelwert"));
      set("lamp", m.lampPower > 0.005 ? `${watt(m.lampPower)} ` : "aus", small(m.lampPower > 0.005 ? `Glühfaden ${num(Math.round(m.lampKelvin / 10) * 10)} K` : ""));
      set("drive", `${watt(Math.max(0, m.drivePower))}`);
      break;
    }
    case "both": {
      set("current", `${unit(m.currentMean, "A")} `, small(Math.abs(m.currentMean) < 0.01 ? "" : m.currentMean > 0 ? "Motor" : "Generator"));
      const p = m.sourcePower;
      set("source", Math.abs(p) < 0.05 ? "–" : p > 0 ? `gibt ${watt(p)} ab` : `nimmt ${watt(-p)} auf`);
      const d = m.drivePower;
      set("drive", !m.driveOn ? "Riemen ab" : Math.abs(d) < 0.05 ? "–" : d > 0 ? `treibt mit ${watt(d)}` : `bremst mit ${watt(-d)}`);
      set("emf", `${num(m.emf, 1)} V `, small(`Netzgerät ${num(values.switchOn ? values.voltage : 0, 1)} V`));
      break;
    }
  }

  let message = "";
  if (scenario.id === "motor" && m.switchOn && values.load > 0 && Math.abs(m.rpmNow) < 3 && m.time > 2) {
    message = "Zu viel Last: Der Motor bleibt stehen. Last verringern oder die Spannung erhöhen.";
  } else if (m.lagging && !m.paused) {
    message = `Ihr Gerät schafft dieses Tempo nicht ganz: etwa ${tempoText(m.actualTimeScale)} statt ${tempoText(m.timeScale)}.`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
