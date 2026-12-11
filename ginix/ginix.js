// GINIX-Experiment – the page around the simulation: scenarios, controls, readouts, texts, the upload of one's own
// picture. The simulation (Unity, build in sim/) takes commands of GinixBridge (unity-simulations/Assets/Ginix/Scripts)
// and reports its state after every computation; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, slider, segmented, switchButton, chip, iconButton, icon, section, el,
         scenarioText } from "../assets/sim.js";

const sim = loadSimulation(document.getElementById("stage"), { buildUrl: "sim", name: "sim" });

const num = (value, digits = 0) =>             // German notation: decimal comma
  value.toLocaleString("de-DE", { minimumFractionDigits: digits, maximumFractionDigits: digits });
// three significant digits
const sig = (value, n = 3) => {
  if (!value || !isFinite(value)) return num(value || 0);
  const e = Math.floor(Math.log10(Math.abs(value)));
  return num(value, Math.max(0, n - 1 - e));
};
// a position along the beam: mm below a metre (more digits near the source), m above
const position = (m) => (m < 0.01 ? `${num(1000 * m, 2)} mm` : m < 1 ? `${num(1000 * m, 1)} mm` : `${num(m, 3)} m`);
const length = (m) => (m < 1e-6 ? `${sig(m * 1e9)} nm` : m < 1e-3 ? `${sig(m * 1e6)} µm` : m < 1 ? `${sig(m * 1e3)} mm` : `${sig(m)} m`);
const SUPERSCRIPT = "⁰¹²³⁴⁵⁶⁷⁸⁹";
const number = (x) => {                         // over many decades: 0,033 · 577 · 1,2 · 10⁻⁴
  const a = Math.abs(x);
  if (a === 0) return "0";
  if (a >= 1e4 || a < 1e-3) {
    const e = Math.floor(Math.log10(a));
    const exponent = (e < 0 ? "⁻" : "") + String(Math.abs(e)).split("").map((d) => SUPERSCRIPT[+d]).join("");
    return `${num(x / 10 ** e, 1)} · 10${exponent}`;
  }
  return sig(x);
};

const DETECTOR = 5.23167;                        // the real experiment's distance (the carpet notebook's)
const LATTICE_RANGE = [0.002, 2.5], OBJECT_RANGE = [0.005, 4.5];
const ORDER_GAP = 1.05;                          // the object at least 5 % behind the lattice (one order only)

const MATERIALS = [
  ["Si", "Silizium"], ["Au", "Gold"], ["Ta", "Tantal"], ["W", "Wolfram"], ["Ni", "Nickel"], ["C", "Kohlenstoff"],
  ["PS", "Polystyrol"],
];
const materialName = (key) => (MATERIALS.find(([k]) => k === key) ?? [key, key])[1];


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  cone:         { color: "var(--grey)", name: "Strahlkegel", title: "Der unsichtbare Röntgenstrahl: der Kegel vom Fokus zum Rand des Detektorfensters" },
  carpetInBeam: { color: "var(--paper)", name: "Teppich im Strahl", title: "Der Talbot-Teppich an seinem Ort im Strahl, quer gedehnt, so dass er den Kegel füllt" },
  labels:       { color: "var(--paper)", name: "Beschriftung", title: "Fokus, Gitter, Objekt und Detektor mit ihren Abständen von der Quelle" },
};
const ALL_OFF = Object.fromEntries(Object.keys(HELPERS).map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state (GinixPreset), merged over BASE; controls: the panel's groups; helpers: the chips
// that can show something there; show: which are on; hud: the readouts; text: what to look at, one thing to try.

const BASE = {
  tab: "both", energyKeV: 8, source: "kb", detectorZ: DETECTOR,
  lattice: { on: true, z: 0.009071, material: "Si", period: 10e-6, duty: 1 / 3, thickness: 8.5e-6, inverse: false },
  object: { on: true, z: 0.15, image: "tiger", material: "Ta", thickness: 2e-6, width: 1e-3, invert: false },
  carpet: { mode: "object", at: "object", from: 1.733, to: 5.2 },
  objectMonitor: "intensity",
};

const SCENARIOS = [
  {
    id: "lattice",
    title: "Gitter",
    preset: { tab: "lattice", object: { on: false } },
    controls: ["source", "energy", "lattice", "objectPlane", "detector"],
    helpers: ["cone", "labels"],
    show: { labels: true },
    hud: "lattice",
    text: `
      <h2>Das Gitter im Kegelstrahl</h2>
      <p>Ein Netz aus Silizium mit 10 µm Periode, 8,5 µm dick, steht 9 mm hinter dem Fokus. Es verschiebt die Phase der
      Welle um fast eine halbe Wellenlänge und schwächt sie kaum. Unsichtbar ist es trotzdem nicht: Hinter jeder Kante
      entstehen Beugungsstreifen, und schon nach wenigen Millimetern trägt die Welle das Muster des Gitters. Im
      Kegelstrahl wächst dieses Muster mit dem Abstand von der Quelle: In der Objektebene bei 15 cm ist die Periode
      16-mal so groß, am Detektor fast 600-mal.</p>
      <p>Der Trick dahinter ist der Fresnelsche Skalierungssatz: Ein Kegelstrahl verhält sich wie ein Parallelstrahl über
      einen kürzeren, effektiven Abstand, mit allen Maßen vergrößert. Darum sehen beide Monitore fast dasselbe Bild.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Das Gitter langsam vom Fokus wegschieben: Die Quadrate
      werden kleiner, die Streifen an den Kanten breiter. Und mit dem Wellenleiter als Quelle werden sie schärfer.</p>`,
  },
  {
    id: "object",
    title: "Objekt",
    preset: { tab: "object", lattice: { on: false }, object: { material: "C", thickness: 3.4e-6 } },
    controls: ["source", "energy", "object", "detector"],
    helpers: ["cone", "labels"],
    show: { labels: true },
    hud: "object",
    text: `
      <h2>Ein Tiger, den man nicht sieht</h2>
      <p>Der Tiger ist aus Kohlenstoff, 1 mm breit und 3,4 µm dick: Er verschiebt die Phase der Welle um etwa ein
      Bogenmaß, verschluckt aber nur 0,3 % des Lichts. Direkt hinter ihm ist die Intensität deshalb fast überall gleich
      – in seiner eigenen Ebene ist er unsichtbar. Erst auf dem Weg zum Detektor laufen die Teilwellen ineinander, und
      an jeder Kante entstehen helle und dunkle Streifen: Der Detektor sieht ein Hologramm, kein Schattenbild.</p>
      <p>Die Vergrößerung ist das Verhältnis der Abstände von der Quelle, hier etwa 35-fach. Je näher der Tiger am Fokus
      steht, desto größer wird er auf dem Detektor.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Den linken Monitor auf „Phase“ stellen: Dort ist der
      Tiger. Dann den Wellenleiter als Quelle wählen – die Streifen werden feiner, weil die kleinere Quelle sie weniger
      verwischt.</p>`,
  },
  {
    id: "both",
    title: "Gitter und Objekt",
    preset: { tab: "both" },
    controls: ["source", "energy", "lattice", "object", "detector"],
    helpers: ["cone", "labels"],
    show: { labels: true },
    hud: "both",
    text: `
      <h2>Der Tiger im Muster des Gitters</h2>
      <p>Jetzt stehen beide im Strahl: das Gitter nahe am Fokus, dahinter ein Tiger aus Tantal, 2 µm dick, der die Phase
      um gut drei Bogenmaß verschiebt und gut 40 % des Lichts schluckt. Er wird nicht mehr gleichmäßig beleuchtet,
      sondern vom Beugungsmuster des Gitters, und am Detektor überlagern sich die Hologramme beider.</p>
      <p>Solche strukturierten Beleuchtungen werden in der Röntgenbildgebung genutzt, um aus den Hologrammen mehr über
      die Probe herauszuholen – das Rechnen zurück zum Objekt ist hier nicht Teil der Simulation.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Ein eigenes Bild als Probe laden (unter „Objekt“). Und
      das Objekt Richtung Detektor schieben: Es wird kleiner, das Gitter dahinter größer.</p>`,
  },
  {
    id: "carpet",
    title: "Talbot-Teppich",
    preset: { tab: "carpet", lattice: { z: 1.733 }, object: { on: false, z: 3.467 }, carpet: { mode: "object", at: "object", from: 1.733, to: 5.2 } },
    controls: ["source", "energy", "carpet", "lattice", "detector"],
    helpers: ["carpetInBeam", "cone", "labels"],
    show: { carpetInBeam: true, labels: true },
    hud: "carpet",
    text: `
      <h2>Der Talbot-Teppich</h2>
      <p>Ein Gitter bildet sich hinter sich selbst wieder ab: im Parallelstrahl nach dem Talbot-Abstand
      <span class="formula"><i>z</i><sub>T</sub> = 2<i>g</i>²/<i>λ</i></span>, um eine halbe Periode verschoben schon
      nach der Hälfte, und dazwischen entstehen verwickelte Muster. Der linke Monitor zeigt alle Objektebenen auf einmal:
      Jede Spalte ist das Profil durch eine Lücke des Gitters an einer Stelle des Strahls. Darunter die Sichtbarkeit der
      Streifen, die gestrichelten Linien markieren die Talbot-Ordnungen.</p>
      <p>Das Gitter steht hier 1,7 m hinter dem Fokus, weiter als der halbe Talbot-Abstand von 0,65 m, sonst wäre keine
      Ordnung erreichbar. Der rechte Monitor zeigt das Muster an der markierten Stelle, vier Perioden breit; der
      Teppich im Strahl liegt an seinem wahren Ort, nur quer gedehnt.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Die Objektebene über die gestrichelte Linie schieben:
      Dort ist die Sichtbarkeit klein, denn das fast reine Phasengitter bildet sich als Phase ab. Dann „Gitter wandert“
      wählen: Der Teppich wird zum Fächer.</p>`,
  },
];


// ---- page state ----

let scenario = SCENARIOS[2];
let values = {};                                            // the current settings (start: the scenario's preset)
let show = {};                                              // display chips; kept while the master switch is off
let helpersOn = true;                                       // the master switch over the chips
let view = "start";
let lastState = null;
let customImage = null;                                     // {size, data}: the viewer's picture, this session only
let dragging = false;

const block = document.getElementById("sim");
const stage = document.getElementById("stage");
const tabs = document.getElementById("scenarios");
const toolbar = document.getElementById("toolbar");
const panel = document.getElementById("panel");
const hud = document.getElementById("hud");
const textBox = document.getElementById("scenario-text");
const notice = document.getElementById("notice");
const fullscreenButton = document.getElementById("fullscreen");

const flags = () => (helpersOn ? { ...ALL_OFF, ...show } : ALL_OFF);
const sendHelpers = () => sim.send("SetHelpers", flags());
const clone = (o) => JSON.parse(JSON.stringify(o));
const merge = (base, over) => {
  const out = clone(base);
  for (const [k, v] of Object.entries(over ?? {})) out[k] = v && typeof v === "object" && !Array.isArray(v) ? { ...out[k], ...v } : v;
  return out;
};


function applyScenario(next) {
  scenario = next;
  values = merge(BASE, next.preset);
  if (values.object.image === "custom" && !customImage) values.object.image = "tiger";
  show = Object.fromEntries(next.helpers.map((k) => [k, !!next.show[k]]));
  sim.send("ApplyPreset", { ...values, show: flags() });
  [...tabs.children].forEach((tab) => tab.setAttribute("aria-selected", tab.dataset.id === next.id));
  textBox.replaceChildren(scenarioText(next.text));
  setView("start", false);
  buildHud();
  renderPanel();
}


// ---- tabs, toolbar, stage tools (built once) ----

tabs.append(...SCENARIOS.map((s) => el("button", {
  type: "button", class: "tab", role: "tab", "data-id": s.id, "aria-selected": "false", "aria-controls": "scenario-text",
  onclick: () => { if (s !== scenario) applyScenario(s); },
}, s.title)));

// the views: Übersicht, Probe (the stages close), Monitore; a double-click brings close what it points at
const VIEWS = [["start", "Übersicht"], ["sample", "Probe"], ["monitors", "Monitore"]];
const viewButtons = VIEWS.map(([id, label]) => el("button", { type: "button", "aria-pressed": id === view,
  onclick: () => setView(id === view && id !== "start" ? "start" : id) }, label));
const viewGroup = el("div", { class: "segmented", role: "group", "aria-label": "Ansicht" }, ...viewButtons);
viewButtons[1].title = "Gitter und Probe aus der Nähe (Doppelklick auf eine Stufe)";
viewButtons[2].title = "Die drei Monitore (Doppelklick auf die Monitore)";

function setView(next, send = true) {
  view = next;
  if (send) sim.send("SetView", next);
  viewButtons.forEach((b, i) => b.setAttribute("aria-pressed", VIEWS[i][0] === next));
}

toolbar.append(
  iconButton({ icon: "restart", label: "Neustart: die Einstellungen des Versuchs", onClick: () => applyScenario(scenario) }),
  viewGroup);

const full = fullscreen(block, (on) => {
  const label = on ? "Vollbild beenden (Esc)" : "Vollbild";
  fullscreenButton.replaceChildren(icon(on ? "collapse" : "expand"));
  fullscreenButton.setAttribute("aria-label", label);
  fullscreenButton.title = label;
});
fullscreenButton.addEventListener("click", () => full.toggle());

stage.querySelector("canvas").addEventListener("dblclick", (e) => {
  if (view !== "start") { setView("start"); return; }
  const r = e.currentTarget.getBoundingClientRect();
  sim.send("SetViewAt", { x: (e.clientX - r.left) / r.width, y: 1 - (e.clientY - r.top) / r.height, detail: "sample" });
  setView("close", false);
});

// while a slider is held the simulation computes a coarse preview; released, the full picture
panel.addEventListener("pointerdown", (e) => {
  if (e.target.matches('input[type="range"]')) { dragging = true; sim.send("SetDragging", true); }
});
window.addEventListener("pointerup", () => {
  if (dragging) { dragging = false; sim.send("SetDragging", false); }
});


// ---- side panel (again on every scenario change) ----

const log10 = Math.log10;

// a slider on a log scale (positions from millimetres to metres, as in the carpet app)
function logSlider({ label, range, value, onInput }) {
  const row = slider({ label, min: log10(range[0]), max: log10(range[1]), step: 0.001, value: log10(value),
                       format: (v) => position(10 ** v), onInput: (v) => onInput(10 ** v) });
  row.set = (z) => {
    row.input.value = log10(z);
    row.querySelector("output").textContent = position(z);
    row.input.style.setProperty("--fill", `${100 * (log10(z) - log10(range[0])) / (log10(range[1]) - log10(range[0]))}%`);
  };
  return row;
}

function select({ label, options, value, onChange }) {
  const box = el("select", { onchange: (e) => onChange(e.target.value) },
                 ...options.map(([v, text]) => el("option", { value: v, selected: v === value }, text)));
  return el("div", { class: "field" }, el("label", {}, label), el("span"), box);
}

function numberField({ label, min, max, step, value, unit, hint, onChange }) {
  const input = el("input", { type: "number", min, max, step, value, inputmode: "decimal" });
  input.addEventListener("change", () => {
    const v = Math.min(max, Math.max(min, parseFloat(String(input.value).replace(",", ".")) || value));
    input.value = v;
    onChange(v);
  });
  return el("div", { class: "field" }, el("label", {}, label), el("span"),
            el("div", { class: "number" }, input, el("span", {}, unit)), hint ? el("p", { class: "hint" }, hint) : null);
}

function group(title, extra, ...rows) {
  return el("div", { class: "subgroup" }, el("div", { class: "subgroup-head" }, el("span", {}, title), extra), ...rows);
}

function more(...rows) {
  return el("details", { class: "more" }, el("summary", {}, "Mehr"), el("div", { class: "more-body" }, ...rows));
}

const sendLattice = (part) => sim.send("SetLattice", part);
const sendObject = (part) => sim.send("SetObject", part);

let latticeSlider = null, objectSlider = null;

function renderPanel() {
  const L = values.lattice, O = values.object, C = values.carpet;
  const carpet = scenario.id === "carpet";
  // the lattice upstream of the object plane (one order only): wherever both are in the beam or the plane is looked at,
  // and for the carpet's object scan
  const keepOrder = () => (L.on && (scenario.id === "both" || scenario.id === "lattice")) || (carpet && C.mode === "object");

  const latticeGroup = () => {
    latticeSlider = logSlider({ label: carpet ? "Position des Gitters" : "Position", range: LATTICE_RANGE, value: L.z,
      onInput: (z) => {
        if (keepOrder()) z = Math.min(z, values.object.z / ORDER_GAP);
        L.z = z;
        latticeSlider.set(z);
        sendLattice({ z });
      } });
    const rows = [latticeSlider,
      more(
        select({ label: "Material", options: MATERIALS, value: L.material, onChange: (v) => { L.material = v; sendLattice({ material: v }); } }),
        slider({ label: "Periode", min: 2, max: 40, step: 0.5, value: L.period * 1e6, format: (v) => `${num(v, 1)} µm`,
                 onInput: (v) => { L.period = v * 1e-6; sendLattice({ period: L.period }); } }),
        slider({ label: "Stegbreite", min: 10, max: 90, step: 1, value: Math.round(L.duty * 100), format: (v) => `${num(v)} % der Periode`,
                 onInput: (v) => { L.duty = v / 100; sendLattice({ duty: L.duty }); } }),
        slider({ label: "Dicke", min: 0.5, max: 30, step: 0.5, value: L.thickness * 1e6, format: (v) => `${num(v, 1)} µm`,
                 onInput: (v) => { L.thickness = v * 1e-6; sendLattice({ thickness: L.thickness }); } }),
        segmented({ label: "Form", value: L.inverse ? "inverse" : "mesh",
                    options: [{ value: "mesh", label: "Netz" }, { value: "inverse", label: "Invers" }],
                    onChange: (v) => { L.inverse = v === "inverse"; sendLattice({ inverse: L.inverse }); } })),
    ];
    const toggle = scenario.id === "both"
      ? switchButton({ label: "", checked: L.on, onChange: (on) => { L.on = on; sendLattice({ on }); } })
      : null;
    return group("Gitter", toggle, ...rows);
  };

  const objectRows = () => {
    objectSlider = logSlider({ label: "Position", range: OBJECT_RANGE, value: O.z,
      onInput: (z) => {
        if (keepOrder()) z = Math.max(z, values.lattice.z * ORDER_GAP);
        O.z = z;
        objectSlider.set(z);
        sendObject({ z });
      } });
    return objectSlider;
  };

  const imageChoice = () => {
    const file = el("input", { type: "file", accept: "image/png,image/jpeg", hidden: true });
    file.addEventListener("change", () => { if (file.files[0]) loadPicture(file.files[0]); });
    const control = segmented({ label: "Bild", value: O.image,
      options: [{ value: "tiger", label: "Tiger" }, { value: "custom", label: "Eigenes Bild …" }],
      onChange: (v) => {
        if (v === "custom") {
          if (!customImage || O.image === "custom") file.click();   // a click on the chosen one loads another
          if (!customImage) { markImage(O.image); return; }
        }
        O.image = v;
        sendObject({ image: v });
      } });
    control.append(file, el("p", { class: "hint" }, "Ihr Bild bleibt in Ihrem Browser."));
    imageControl = control;
    return control;
  };

  const objectGroup = () => {
    const toggle = scenario.id === "both"
      ? switchButton({ label: "", checked: O.on, onChange: (on) => { O.on = on; sendObject({ on }); } })
      : null;
    return group("Objekt", toggle,
      objectRows(),
      imageChoice(),
      slider({ label: "Dicke", min: 0.1, max: 10, step: 0.1, value: O.thickness * 1e6, format: (v) => `${num(v, 1)} µm ${materialName(O.material)}`,
               onInput: (v) => { O.thickness = v * 1e-6; sendObject({ thickness: O.thickness }); } }),
      slider({ label: "Breite", min: 0.1, max: 2, step: 0.05, value: O.width * 1e3, format: (v) => `${num(v, 2)} mm`,
               onInput: (v) => { O.width = v * 1e-3; sendObject({ width: O.width }); } }),
      more(
        select({ label: "Material", options: MATERIALS, value: O.material, onChange: (v) => { O.material = v; sendObject({ material: v }); renderPanel(); } }),
        switchButton({ label: "Invertieren (Weiß ist Material)", checked: O.invert, onChange: (on) => { O.invert = on; sendObject({ invert: on }); } })));
  };

  const controls = {
    source: () => segmented({ label: "Quelle", value: values.source,
      options: [{ value: "kb", label: "KB-Fokus" }, { value: "waveguide", label: "Wellenleiter" }],
      onChange: (v) => { values.source = v; sim.send("SetSource", v); } }),
    energy: () => slider({ label: "Energie", min: 5, max: 20, step: 0.1, value: values.energyKeV,
      format: (v) => `${num(v, 1)} keV`, onInput: (v) => { values.energyKeV = v; sim.send("SetEnergy", v); } }),
    lattice: latticeGroup,
    object: objectGroup,
    objectPlane: () => group("Objektebene", null, objectRows(),
      el("p", { class: "hint" }, "Wo der linke Monitor hinschaut; das Objekt ist ausgefahren.")),
    detector: () => numberField({ label: "Detektor", min: DETECTOR - 0.1, max: DETECTOR + 0.1, step: 0.001, value: values.detectorZ,
      unit: "m", hint: "Der Detektor steht fest; das Feld gleicht nur den Abstand an.",
      onChange: (v) => { values.detectorZ = v; sim.send("SetDetectorZ", v); } }),
    carpet: () => {
      const objectScan = C.mode === "object";
      const plane = objectScan ? null : C.at === "detector" ? values.detectorZ : O.z;
      const upper = objectScan ? values.detectorZ * 0.999 : plane * 0.999;
      const lower = objectScan ? values.lattice.z : LATTICE_RANGE[0];
      const fromSlider = logSlider({ label: "Von", range: [Math.max(0.002, lower), upper], value: Math.max(lower, Math.min(C.from, upper)),
        onInput: (z) => { C.from = Math.min(z, C.to * 0.98); fromSlider.set(C.from); sim.send("SetCarpet", { from: C.from }); } });
      const toSlider = logSlider({ label: "Bis", range: [Math.max(0.002, lower), upper], value: Math.max(lower, Math.min(C.to, upper)),
        onInput: (z) => { C.to = Math.max(z, C.from * 1.02); toSlider.set(C.to); sim.send("SetCarpet", { to: C.to }); } });
      const rows = [
        segmented({ label: "Es wandert", value: C.mode,
          options: [{ value: "object", label: "Objektebene" }, { value: "lattice", label: "Gitter" }],
          onChange: (v) => {
            C.mode = v;
            if (v === "object") { C.from = values.lattice.z; C.to = 5.2; values.object.z = Math.max(values.object.z, values.lattice.z * ORDER_GAP); }
            else { C.from = 0.3; C.to = Math.min(3, (C.at === "detector" ? values.detectorZ : values.object.z) * 0.95); }
            sim.send("SetCarpet", { mode: v, from: C.from, to: C.to });
            renderPanel();
          } }),
      ];
      if (!objectScan) {
        rows.push(segmented({ label: "Fest", value: C.at,
          options: [{ value: "object", label: "Objektebene" }, { value: "detector", label: "Detektor" }],
          onChange: (v) => {
            C.at = v;
            C.to = Math.min(C.to, (v === "detector" ? values.detectorZ : values.object.z) * 0.95);
            sim.send("SetCarpet", { at: v, to: C.to });
            renderPanel();
          } }));
      }
      rows.push(group(objectScan ? "Bereich der Objektebene" : "Bereich des Gitters", null, fromSlider, toSlider));
      // the scanned element's position is the marker; the object plane is fixed in the lattice scan at the object
      if (objectScan || C.at === "object") {
        rows.push(group(objectScan ? "Objektebene (Marke)" : "Objektebene", null, objectRows()));
      }
      return el("div", { class: "panel-section" }, ...rows);
    },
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
  const monitor = carpet ? null : segmented({ label: "Linker Monitor", value: values.objectMonitor,
    options: [{ value: "intensity", label: "Intensität" }, { value: "phase", label: "Phase" }],
    onChange: (v) => { values.objectMonitor = v; sim.send("SetObjectMonitor", v); } });
  const display = section("Anzeige", master, el("div", { class: "chip-grid" }, ...chips), monitor);

  panel.replaceChildren(experiment, display);
}


// ---- one's own picture: read in the browser, drawn letterboxed on white into a square, its grey values sent ----

const PICTURE_SIZE = 512;
let imageControl = null;

function markImage(value) {
  imageControl?.querySelectorAll("button").forEach((b, i) => b.setAttribute("aria-pressed", (i === 1) === (value === "custom")));
}

async function loadPicture(file) {
  try {
    const bitmap = await createImageBitmap(file);
    const canvas = document.createElement("canvas");
    canvas.width = canvas.height = PICTURE_SIZE;
    const ctx = canvas.getContext("2d", { willReadFrequently: true });
    ctx.fillStyle = "#fff";                                 // transparent → white: no material
    ctx.fillRect(0, 0, PICTURE_SIZE, PICTURE_SIZE);
    const scale = PICTURE_SIZE / Math.max(bitmap.width, bitmap.height);
    const w = bitmap.width * scale, h = bitmap.height * scale;
    ctx.drawImage(bitmap, (PICTURE_SIZE - w) / 2, (PICTURE_SIZE - h) / 2, w, h);
    const rgba = ctx.getImageData(0, 0, PICTURE_SIZE, PICTURE_SIZE).data;
    const grey = new Uint8Array(PICTURE_SIZE * PICTURE_SIZE);
    for (let i = 0; i < grey.length; i++) {
      grey[i] = Math.round(0.299 * rgba[4 * i] + 0.587 * rgba[4 * i + 1] + 0.114 * rgba[4 * i + 2]);
    }
    let binary = "";
    for (let i = 0; i < grey.length; i += 0x8000) binary += String.fromCharCode(...grey.subarray(i, i + 0x8000));
    customImage = { size: PICTURE_SIZE, data: btoa(binary) };
    sim.send("SetObjectImage", customImage);
    values.object.image = "custom";
    sendObject({ image: "custom" });
    markImage("custom");
  } catch (e) {
    showNotice("Das Bild ließ sich nicht lesen (PNG oder JPEG).");
    markImage(values.object.image);
  }
}

function showNotice(text) {
  notice.textContent = text;
  notice.hidden = false;
  clearTimeout(showNotice.timer);
  showNotice.timer = setTimeout(() => { notice.hidden = true; }, 4000);
}


// ---- readouts on the stage (per tab) ----

const HUDS = {
  lattice: [["source", "Quelle"], ["energy", "Energie"], ["latticeM", "Vergrößerung"], ["latticeF", "z_eff / z_T", true], ["compute", "Rechnung", true]],
  object: [["source", "Quelle"], ["energy", "Energie"], ["objectM", "Vergrößerung"], ["objectF", "Fresnelzahl", true], ["compute", "Rechnung", true]],
  both: [["source", "Quelle"], ["energy", "Energie"], ["objectM", "Vergrößerung"], ["objectF", "Fresnelzahl", true], ["compute", "Rechnung", true]],
  carpet: [["source", "Quelle"], ["energy", "Energie"], ["talbot", "Talbot-Abstand"], ["mark", "An der Marke", true], ["compute", "Rechnung", true]],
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

function showState(m) {
  set("source", `${m.xraySource === "waveguide" ? "Wellenleiter" : "KB-Fokus"} `, small(length(m.sourceFwhm)));
  set("energy", `${num(m.energyKeV, 1)} keV `, small(`λ = ${num(m.wavelength * 1e9, 3)} nm`));
  set("compute", m.computing ? "rechnet …" : m.preview ? "Vorschau" : `${num(m.computeMs / 1000, 2)} s`);
  const lo = m.latticeToObject, ld = m.latticeToDetector, od = m.objectToDetector;
  set("latticeM", ld.valid ? `${sig(ld.M)}× ` : "–", ld.valid ? small(`Objektebene ${sig(lo.M)}×`) : "");
  set("latticeF", ld.valid ? `${number(ld.zEffOverTalbot)} ` : "–", small("am Detektor"));
  set("objectM", od.valid ? `${sig(od.M)}× ` : "–", small("Objekt → Detektor"));
  set("objectF", od.valid ? `${number(od.fresnelPixel)} ` : "–", small("pro Pixel"));
  set("talbot", `${num(m.talbot, 2)} m`);
  const zl = m.zL, z = m.carpetMode === "lattice" ? null : m.zO;
  if (z !== null && zl > 0 && z > zl) set("mark", `z_eff/z_T = ${num(zl * (z - zl) / z / m.talbot, 2)}`);
  else set("mark", position(zl), small(" Gitter"));
}

sim.onMessage((m) => {
  if (m.type !== "state") return;
  lastState = m;
  showState(m);
});


// ---- start ----

applyScenario(scenario);
