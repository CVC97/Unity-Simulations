// Newtons Eimer – the page around the simulation: scenarios, controls, readouts, texts.
// The simulation (Unity, build in sim/) takes commands of BucketBridge (unity-simulations/Assets/Bucket/Scripts) and
// reports its state ~10 times per second; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, switchButton, chip, iconButton, button, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });
const vec = (symbol, index = "") =>            // a vector: bold italic, no arrow (the site's convention, noir.css)
  `<span class="vec">${symbol}</span>${index ? `<sub>${index}</sub>` : ""}`;
const clock = (seconds) => {
  const s = Math.max(0, Math.floor(seconds));
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, "0")} min`;
};

// Tempo in 1-2-5 steps: the spin-up takes minutes, as in the hall, so most tabs start faster than real time. The
// controller's own factor, not Unity's time scale.
const TEMPI = [0.25, 0.5, 1, 2, 5, 10, 20];
const tempoText = (v) => `${num(v, v < 1 ? 2 : 0)} ×`;

const STAGES = { rest: "in Ruhe", spinup: "Wasser holt auf", rigid: "starre Drehung", spindown: "Wasser läuft nach" };


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  flow:    { color: "var(--paper)", name: "Strömung", title: "Glimmerplättchen im Wasser und eine Farbspur" },
  ideal:   { color: "var(--cone-precession)", name: "Ideale Parabel", title: "Die Parabel bei starrer Drehung und der Wasserstand in Ruhe" },
  cut:     { color: "var(--paper)", name: "Schnitt", title: "Die vordere Hälfte von Glas und Wasser weggeschnitten: das Profil der Oberfläche" },
  forces:  { color: "var(--vec-force)", name: "Kräfte", title: "Die Kräfte auf ein Wasserteilchen an der Oberfläche" },
  profile: { color: "var(--cone-nutation)", name: "Geschwindigkeit", title: "Die Geschwindigkeit des Wassers entlang eines Radius" },
  rays:    { color: "var(--paper)", name: "Strahlen", title: "Einige Lichtstrahlen von der Lampe über die Oberfläche" },
};
const WITH_MASTER = ["labels"];                // no chip: the forces' symbols follow the master switch
const ALL_OFF = Object.fromEntries([...Object.keys(HELPERS), ...WITH_MASTER].map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state; tempo: the Tempo the tab starts with; controls: its sliders; helpers: the chips
// that can show something there; show: which are on; text: what to look at, one thing to try.

const SCENARIOS = [
  {
    id: "bucket",
    title: "Newtons Eimer",
    preset: { rpm: 90, running: false, settled: false },
    tempo: 5,
    controls: ["rpm", "frame"],
    helpers: ["flow", "ideal", "cut", "forces", "profile"],
    show: { flow: true },
    text: `
      <h2>Wann ist die Oberfläche gekrümmt?</h2>
      <p>„Anlaufen“: Das Glas dreht sich sofort, das Wasser darin zunächst nicht – die Oberfläche bleibt eben. Erst
      nach und nach nimmt das Wasser die Drehung auf, vom Boden und vom Rand her, und die Oberfläche wölbt sich zur
      Mulde. Am Ende drehen sich Glas und Wasser gemeinsam, wie ein einziger Körper.</p>
      <p>„Anhalten“: Das Glas steht, das Wasser dreht sich weiter – und seine Oberfläche bleibt gekrümmt. Die Krümmung
      hängt also nicht an der Bewegung des Wassers gegenüber dem Glas, sondern an seiner eigenen Drehung. Der
      Schwimmer in der Mitte zeigt sie an, die Glitzerteilchen machen sie überall sichtbar.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Anlaufen und warten, bis Schwimmer und Glas sich
      gleich schnell drehen. Dann anhalten und die Oberfläche beobachten, bis auch das Wasser steht.</p>`,
  },
  {
    id: "parabola",
    title: "Parabel",
    preset: { rpm: 120, running: true, settled: true },
    tempo: 5,
    controls: ["rpm", "frame"],
    helpers: ["flow", "ideal", "cut", "forces", "profile"],
    show: { ideal: true, cut: true },
    text: `
      <h2>Ein Rotationsparaboloid</h2>
      <p>Dreht sich das Wasser starr, braucht jedes Teilchen eine Kraft zur Achse hin, die es auf seiner Kreisbahn
      hält. Sie kommt vom Druck: Außen muss das Wasser höher stehen als innen. Die Steigung der Oberfläche wächst mit
      dem Abstand <i>r</i> von der Achse, die Oberfläche ist eine Parabel, um die Achse gedreht:
      <span class="formula"><i>z</i> = <i>ω</i>²<i>r</i>²/2<i>g</i></span>.</p>
      <p>Von der Seite verbirgt das Glas die Mulde; der Schnitt nimmt die vordere Hälfte von Glas und Wasser weg, wie
      in einer Zeichnung. Gestrichelt die ideale Parabel und der Wasserstand in Ruhe. Weil kein Wasser verloren geht,
      sinkt die Mitte genau so weit unter den Ruhestand, wie der Rand darüber steigt.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Drehzahl auf 60 U/min halbieren: Der
      Höhenunterschied schrumpft auf ein Viertel. Bis das Wasser die neue Drehzahl angenommen hat, weicht die Oberfläche
      von der Parabel ab.</p>`,
  },
  {
    id: "rotating",
    title: "Mitrotierend",
    preset: { rpm: 90, running: true, settled: true, frame: "bucket" },
    tempo: 1,
    controls: ["rpm", "frame"],
    helpers: ["flow", "ideal", "cut", "forces", "profile"],
    show: { forces: true, cut: true },
    text: `
      <h2>Im Bezugssystem des Eimers</h2>
      <p>Jetzt steht der Eimer, und der Raum dreht sich um ihn. Hier ruht das Wasser – und ist trotzdem gekrümmt. Um
      das zu erklären, braucht es eine Scheinkraft: die Zentrifugalkraft ${vec("F", "zf")}, nach außen. Auf ein
      Wasserteilchen an der Oberfläche wirken außerdem die Gewichtskraft ${vec("G")} und der Druck des umgebenden
      Wassers ${vec("F", "D")}; zusammen heben sie sich auf. Die Oberfläche steht senkrecht auf der Summe aus
      Schwere- und Zentrifugalbeschleunigung, so wie ein See senkrecht auf der Schwere steht.</p>
      <p>Im Laborsystem gibt es keine Zentrifugalkraft: Gewichtskraft und Druck ergeben zusammen die Zentripetalkraft
      ${vec("F", "zp")}, die das Teilchen auf seiner Kreisbahn hält.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Drehzahl ändern: Bis das Wasser wieder
      mitdreht, bewegt es sich gegenüber dem Eimer, und die Corioliskraft ${vec("F", "C")} erscheint.</p>`,
  },
  {
    id: "spinup",
    title: "Anlaufen",
    preset: { rpm: 90, running: true, settled: false },
    tempo: 2,
    controls: ["rpm", "frame"],
    helpers: ["flow", "ideal", "cut", "forces", "profile"],
    show: { flow: true, profile: true, cut: true },
    text: `
      <h2>Wie das Wasser in Gang kommt</h2>
      <p>Allein durch Reibung von der Wand her bräuchte das Wasser Stunden, um mitzudrehen. Schneller geht es über den
      Boden: In einer nur millimeterdünnen Schicht dreht sich das Wasser dort fast mit dem Glas und wird nach außen
      geschleudert. Am Rand steigt es auf und strömt darüber langsam zur Achse zurück. Wie eine Eiskunstläuferin, die
      die Arme anzieht, dreht es sich dabei schneller: Von der Wand wandert eine Front nach innen, außen dreht das
      Wasser schon mit, innen noch nicht.</p>
      <p>Die Pfeile zeigen die Geschwindigkeit entlang eines Radius. Die Glimmerplättchen kippen in der Front, wo das
      Wasser geschert wird, und schimmern dort hell und dunkel; die Farbspur wickelt sich zur Spirale. Bei 90 U/min erreicht die Front den Schwimmer
      nach etwa anderthalb Minuten, nach etwa vier dreht alles mit.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Mit doppelter Drehzahl neu starten: Die Front
      kommt schneller. Und anhalten: Auch das Abbremsen beginnt am Boden.</p>`,
  },
  {
    id: "mirror",
    title: "Flüssigkeitsspiegel",
    preset: { rpm: 60, running: true, settled: true, mirror: true, screenCm: 30 },
    tempo: 1,
    controls: ["rpm", "screen", "frame"],
    helpers: ["flow", "ideal", "cut", "rays"],
    show: { rays: true },
    text: `
      <h2>Ein Spiegel aus Flüssigkeit</h2>
      <p>Ein Paraboloid sammelt paralleles Licht in einem Punkt. Die Lampe über dem Glas schickt paralleles Licht
      senkrecht nach unten; die gewölbte Oberfläche wirft es zurück in den Brennpunkt, in der Höhe
      <span class="formula"><i>f</i> = <i>g</i>/2<i>ω</i>²</span> über ihrem tiefsten Punkt. Mit dem kleinen
      Mattglasschirm lässt er sich suchen: Dort ist der Lichtfleck am kleinsten und hellsten.</p>
      <p>Je schneller das Wasser dreht, desto kürzer die Brennweite. Scharf ist der Fleck nur, solange das Wasser starr
      dreht. Teleskope mit einem Spiegel aus drehendem Quecksilber nutzen das.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Den Schirm verschieben, bis der Fleck am kleinsten
      ist. Dann die Drehzahl ändern: Der Fleck verschwimmt, bis das Wasser die neue Form gefunden hat.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[0];
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;                                       // the master switch over the chips
let paused = false;
let running = false;
let tempoIndex = TEMPI.indexOf(1);
let topView = false;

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
const mirrorTab = () => !!scenario.preset.mirror;


function applyScenario(next) {
  scenario = next;
  values = { rpm: 90, running: false, settled: false, frame: "lab", mirror: false, screenCm: 30, ...next.preset };
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  setTempo(TEMPI.indexOf(next.tempo), false);
  sim.send("ApplyPreset", { ...values, timeScale: TEMPI[tempoIndex], paused, show: flags() });
  setRunning(values.running);
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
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
// Anlaufen | Anhalten: the motor drives the turntable to the set speed, or brakes it to a stop
const runButton = button({ label: "Anlaufen", primary: true, onClick: () => {
  setRunning(!running);
  sim.send("SetRunning", running);
}});
function setRunning(on) {
  running = on;
  runButton.replaceChildren(on ? "Anhalten" : "Anlaufen");
  runButton.title = on ? "Den Drehteller anhalten" : "Den Drehteller anlaufen lassen";
}
const tempoSlider = slider({ label: "Tempo", min: 0, max: TEMPI.length - 1, step: 1, value: tempoIndex,
                             format: (i) => tempoText(TEMPI[i]),
                             onInput: (i) => setTempo(i, true) });
tempoSlider.className = "speed";
tempoSlider.querySelector("label").className = "label-caps";
tempoSlider.title = "Tempo: 1 = Echtzeit";
toolbar.append(
  pauseButton,
  iconButton({ icon: "restart", label: "Neustart", onClick: () => sim.send("Restart") }),
  runButton,
  tempoSlider);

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

// the glass from above, and back (also by a double-click on the stage)
function toggleTop() {
  topView = !topView;
  sim.send("SetView", topView ? "top" : "start");
  topButton.setAttribute("aria-pressed", topView);
  const label = topView ? "Zurück zur Ansicht von vorn" : "Von oben";
  topButton.setAttribute("aria-label", label);
  topButton.title = `${label} (Doppelklick)`;
}
topButton.addEventListener("click", toggleTop);
stage.querySelector("canvas").addEventListener("dblclick", toggleTop);


// ---- side panel (again on every scenario change) ----

function renderPanel() {
  const controls = {
    rpm: () => slider({ label: "Drehzahl", min: 0, max: 180, step: 5, value: values.rpm,
                        format: (v) => `${num(v)} U/min`,
                        onInput: (v) => { values.rpm = v; sim.send("SetRpm", v); } }),
    screen: () => slider({ label: "Höhe des Schirms", min: 4, max: 38, step: 0.5, value: values.screenCm,
                           format: (v) => `${num(v, 1)} cm`,
                           onInput: (v) => { values.screenCm = v; sim.send("SetScreenHeight", v); } }),
    frame: () => segmented({ label: "Bezugssystem", value: values.frame,
                             options: [{ value: "lab", label: "Labor" }, { value: "bucket", label: "Eimer" }],
                             onChange: (v) => { values.frame = v; sim.send("SetFrame", v); } }),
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


// ---- readouts on the stage (the mirror tab shows its own), notices from the simulation ----

const readout = {};

function buildHud() {
  const rows = mirrorTab()
    ? [["bucket", "Eimer"], ["centre", "Wasser Mitte", true], ["focus", "Brennweite"], ["screen", "Schirm"],
       ["spot", "Lichtfleck"]]
    : [["bucket", "Eimer"], ["centre", "Wasser Mitte"], ["rim", "Wasser Rand", true], ["height", "Höhe Rand – Mitte"],
       ["time", "Zeit", true]];
  hud.replaceChildren();
  for (const key of Object.keys(readout)) delete readout[key];
  for (const [key, label, wideOnly] of rows) {
    const cls = wideOnly ? "wide-only" : null;
    readout[key] = el("dd", { class: cls }, "–");
    hud.append(el("dt", { class: cls }, label), readout[key]);
  }
}

const set = (key, ...content) => readout[key]?.replaceChildren(...content);
const rpmText = (rpm) => `${num(Math.abs(Math.round(rpm)))} U/min`;

sim.onMessage((m) => {
  if (m.type !== "state") return;
  if (m.running !== running) setRunning(m.running);
  // the parts are drawn slower than they run when the frames can't keep up (the readout stays true)
  set("bucket", `${rpmText(m.bucketRpm)} `, m.displaySlowed ? el("small", {}, "Bild verlangsamt") : "");
  set("centre", rpmText(m.waterRpmCentre));
  set("rim", rpmText(m.waterRpmRim));
  set("height", `${num(m.heightDiffMm, 1)} mm `, el("small", {}, `Parabel ${num(m.idealDiffMm, 1)} mm`));
  set("time", `${clock(m.time)} `, el("small", {}, STAGES[m.stage] ?? ""));
  // the focus above the liquid's bottom, to compare with the screen; while the liquid at the axis barely turns, far away
  const focus = m.focalLengthMm >= 0 && m.focalLengthMm < 1000;
  set("focus", m.focalLengthMm < 0 ? "–" : focus ? `${num(m.focalLengthMm / 10, 1)} cm ` : "über 1 m",
      focus ? el("small", {}, `Brennpunkt bei ${num((m.centreDepthMm + m.focalLengthMm) / 10, 1)} cm`) : "");
  set("screen", `${num(m.screenCm, 1)} cm`);
  set("spot", m.spotMm < 0 ? "kein Licht" : `Ø ${num(2 * m.spotMm, 1)} mm `,
      m.spotMm < 0 ? "" : el("small", {}, `${num(100 * m.spotShare)} % des Lichts`));

  let message = "";
  if (m.lagging && !m.paused) {
    message = `Ihr Gerät schafft dieses Tempo nicht ganz: etwa ${tempoText(m.actualTimeScale)} statt ${tempoText(m.timeScale)}.`;
  }
  notice.hidden = !message;
  notice.textContent = message;
});


// ---- start ----

applyScenario(SCENARIOS[0]);
