// GINIX-Experiment – the page around the simulation: scenarios, controls, readouts, texts, the upload of one's own
// picture. The simulation (Unity, build in sim/) takes commands of GinixBridge (unity-simulations/Assets/Ginix/Scripts)
// and reports its state after every computation; see the contract in ../design_notes.md.
import { loadSimulation, fullscreen, segmented, switchButton, chip, iconButton, button, icon, section, el,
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
    let e = Math.floor(Math.log10(a));
    if (Math.round(a / 10 ** e * 10) / 10 >= 10) e++;                // 9,99 · 10⁻⁵ is 1,0 · 10⁻⁴
    const exponent = (e < 0 ? "⁻" : "") + String(Math.abs(e)).split("").map((d) => SUPERSCRIPT[+d]).join("");
    return `${num(x / 10 ** e, 1)} · 10${exponent}`;
  }
  return sig(x);
};

// the bench's Fresnel number per pixel (GinixFresnel): contact at the top, the far field at the bottom
const F_MAX = 10, F_MIN = 2e-6;

const DETECTOR = 5.23167;                        // the real experiment's distance (the carpet notebook's)
const LATTICE_RANGE = [0.002, 2.5], OBJECT_RANGE = [0.005, 4.5];
const ORDER_GAP = 1.05;                          // the object at least 5 % behind the lattice (one order only)

const MATERIALS = [
  ["Si", "Silizium"], ["Au", "Gold"], ["Ta", "Tantal"], ["W", "Wolfram"], ["Ni", "Nickel"], ["C", "Kohlenstoff"],
  ["PS", "Polystyrol"],
];
const CUSTOM = ["custom", "Eigenes (δ, β)"];                      // the object's own n = 1 − δ + iβ (Carlo, 2026-12-11)
const materialName = (key) => (key === CUSTOM[0] ? "eigenes Material" : (MATERIALS.find(([k]) => k === key) ?? [key, key])[1]);
// decimals for three significant digits
const sigDigits = (x) => Math.max(0, 2 - Math.floor(Math.log10(Math.max(Math.abs(x), 1e-9))));


// ---- helpers (what the simulation may draw) ----

const HELPERS = {
  cone:         { color: "var(--grey)", name: "Strahl", title: "Der unsichtbare Röntgenstrahl: der Kegel vom Fokus zum Rand des Detektorfensters" },
  carpetInBeam: { color: "var(--paper)", name: "Teppich im Strahl", title: "Der Talbot-Teppich an seinem Ort im Strahl, quer gedehnt, so dass er den Kegel füllt" },
  labels:       { color: "var(--paper)", name: "Beschriftung", title: "Fokus, Gitter, Objekt und Detektor mit ihren Abständen von der Quelle" },
};
const ALL_OFF = Object.fromEntries(Object.keys(HELPERS).map((k) => [k, false]));


// ---- scenarios ----
// preset: the complete start state (GinixPreset), merged over BASE; controls: the panel's groups; helpers: the chips
// that can show something there; show: which are on; hud: the readouts; text: what to look at, one thing to try.

const BASE = {
  tab: "both", energyKeV: 8, source: "kb", detectorZ: DETECTOR,
  bench: { fresnel: F_MAX, kind: "phase", strength: 1 },
  lattice: { on: true, z: 0.009071, material: "Si", period: 10e-6, duty: 1 / 3, thickness: 8.5e-6, inverse: false },
  object: { on: true, z: 0.15, image: "tiger", material: "Ta", delta: 1e-6, beta: 1e-8, thickness: 2e-6, width: 1e-3, invert: false },
  carpet: { mode: "object", at: "object", from: 1.733, to: 5.2 },
  objectMonitor: "intensity",
};

const SCENARIOS = [
  {
    id: "fresnel",
    title: "Vom Schatten zum Hologramm",
    preset: { tab: "fresnel", bench: { fresnel: F_MAX, kind: "phase", strength: 1 } },
    controls: ["benchObject", "fresnel"],
    helpers: ["cone"],
    show: {},
    hud: "fresnel",
    text: `
      <h2>Vom Schatten zum Hologramm</h2>
      <p>Eine ebene Welle fällt auf einen künstlichen Tiger, dahinter fährt ein Detektor weg. Wie das Bild dort aussieht,
      hängt nur von einer Zahl ab, der Fresnelzahl <span class="formula"><i>F</i> = Δ<i>x</i>²/(<i>λ z</i>)</span>:
      Pixelgröße Δ<i>x</i> im Quadrat, geteilt durch Wellenlänge mal Abstand; der Tiger ist 256 Pixel breit. Der erste
      Saum an einer Kante ist etwa √(<i>λ z</i>) = Δ<i>x</i>/√<i>F</i> breit. Im Kontakt, direkt am Objekt, zeigt der
      Detektor ein Schattenbild – ein absorbierender Tiger ist dunkel, ein reiner Phasentiger unsichtbar. Bei
      <i>F</i> um 1 ist der Saum etwa ein Pixel breit, die Kanten bekommen helle und dunkle Säume, das Bild gleicht noch
      dem Objekt (Direktkontrast). Unter <i>F</i> ≈ 0,1 laufen die Säume aller Kanten ineinander: ein Hologramm. Weit weg, wenn auch die
      Fresnelzahl des ganzen Tigers 256² <i>F</i> unter 1 fällt, bleiben Ringe, in denen sich die am Objekt gestreute
      Welle mit der ungestörten überlagert.</p>
      <p>Die Streifen des Tigers sind nur wenige Pixel breit, der Umriss 256. Darum werden die Streifen schon
      holographisch, während der Umriss noch scharf ist.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>„Fahren“ und dem Phasentiger zusehen, wie er aus dem
      Nichts erscheint. Dann auf „Absorbierend“ stellen und noch einmal: Der Schatten verliert seine Schärfe, bekommt
      Säume und löst sich in Streifen auf.</p>`,
  },
  {
    id: "both",
    title: "GINIX",
    preset: { tab: "both" },
    controls: ["beam", "lattice", "object", "detector"],
    helpers: ["cone", "labels"],
    show: { labels: true },
    hud: "both",
    text: `
      <h2>Der Aufbau an der Beamline</h2>
      <p>Hier ist die Quelle kein paralleler Strahl, sondern ein Fokus von wenigen hundert Nanometern; dahinter
      läuft das Licht kegelförmig auseinander. Was 15 cm hinter dem Fokus steht, erscheint auf dem Detektor 5,2 m weiter
      etwa 35-fach vergrößert, und es wirkt wie ein Parallelstrahl über einen kürzeren, effektiven Abstand – der
      Fresnelsche Skalierungssatz. Darum gelten die Fresnelzahlen des ersten Reiters auch hier.</p>
      <p>Nahe am Fokus steht ein Netz aus Silizium mit 10 µm Periode. Es verschiebt die Phase um fast eine halbe
      Wellenlänge und schwächt die Welle kaum, doch hinter jeder Kante entstehen Streifen: Der Tiger aus Tantal wird nicht
      gleichmäßig beleuchtet, sondern vom Beugungsmuster des Gitters, und am Detektor überlagern sich die Hologramme
      beider. Mit den Schaltern lassen sich Gitter und Objekt einzeln herausfahren.</p>
      <p class="note"><span class="label-caps">Probieren Sie</span>Das Gitter ausschalten und den Tiger aus Kohlenstoff
      machen (unter „Material“): Er ist in seiner Ebene unsichtbar, auf dem Detektor aber deutlich. Dann den linken
      Monitor auf „Phase“ stellen. Und ein eigenes Bild als Probe laden.</p>`,
  },
  {
    id: "carpet",
    title: "Talbot-Teppich",
    preset: { tab: "carpet", lattice: { z: 1.733 }, object: { on: false, z: 3.467 }, carpet: { mode: "object", at: "object", from: 1.733, to: 5.2 } },
    controls: ["beam", "carpet", "lattice", "detector"],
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

let scenario = SCENARIOS[0];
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
  setDriving(false, false);
  labelCloseView();
  buildHud();
  renderPanel();
}


// ---- tabs, toolbar, stage tools (built once) ----

tabs.append(...SCENARIOS.map((s) => el("button", {
  type: "button", class: "tab", role: "tab", "data-id": s.id, "aria-selected": "false", "aria-controls": "scenario-text",
  onclick: () => { if (s !== scenario) applyScenario(s); },
}, s.title)));

// the views: Übersicht, the stage close up (Gitter in the tabs where the lattice is what matters, else Objekt; Carlo,
// 2026-12-11: not "Probe"), Monitore; a double-click brings close what it points at
const VIEWS = [["start", "Übersicht"], ["sample", "Objekt"], ["monitors", "Monitore"]];
const viewButtons = VIEWS.map(([id, label]) => el("button", { type: "button", "aria-pressed": id === view,
  onclick: () => setView(id === view && id !== "start" ? "start" : id) }, label));
const viewGroup = el("div", { class: "segmented", role: "group", "aria-label": "Ansicht" }, ...viewButtons);
viewButtons[2].title = "Die drei Monitore; Ziehen verschiebt die Ansicht längs der Monitore (Doppelklick: einer allein)";

// the close view's button names what it brings close; on the bench the detector and its one monitor
function labelCloseView() {
  const bench = scenario.id === "fresnel", lattice = scenario.id === "carpet";
  viewButtons[1].textContent = bench ? "Detektor" : lattice ? "Gitter" : "Objekt";
  viewButtons[1].title = bench ? "Der Detektor aus der Nähe (Doppelklick)"
    : `${lattice ? "Das Gitter" : "Das Objekt auf seiner Membran"} aus der Nähe (Doppelklick auf eine Stufe)`;
  viewButtons[2].textContent = bench ? "Monitor" : "Monitore";
  driveButton.hidden = !bench;
}

// Fahren: the detector drives away from the tiger, towards the far field (the bench only)
let driving = false;
const driveButton = button({ label: "Fahren", primary: true, onClick: () => setDriving(!driving, true) });
driveButton.title = "Den Detektor vom Objekt wegfahren";
function setDriving(on, send) {
  driving = on;
  if (send) {
    if (on && values.bench.fresnel <= F_MIN * 1.1) { values.bench.fresnel = F_MAX; sim.send("SetFresnel", F_MAX); }   // from the start again
    sim.send("SetDrive", on);
  }
  driveButton.replaceChildren(on ? "Anhalten" : "Fahren");
}

function setView(next, send = true) {
  view = next;
  if (send) sim.send("SetView", next);
  viewButtons.forEach((b, i) => b.setAttribute("aria-pressed", VIEWS[i][0] === next));
}

toolbar.append(
  iconButton({ icon: "restart", label: "Neustart: die Einstellungen des Versuchs", onClick: () => applyScenario(scenario) }),
  driveButton,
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
// Each parameter set is a card with its title (Strahl, Gitter, Objekt, Detektor; Carlo, 2026-12-11: the titles have to
// read as the headings of their settings), every value a slider with a number field beside it for exact input.

const log10 = Math.log10;
let fieldIds = 0;

// a value: label, a number field with its unit, a slider below (on a log scale for positions, as in the carpet app).
// scale: shown = value × scale (m → mm, m → µm); digits(shown): decimals in the field. onInput(value) may return the
// value it settled on (kept in order, clamped), which the row then shows.
function valueField({ label, min, max, step, value, unit, scale = 1, digits = () => 2, log = false, slider: withSlider = true, hint, onInput,
                      toText = (v) => v * scale, fromText = (x) => x / scale, format = null }) {
  const id = `value-${++fieldIds}`;
  const toRange = (v) => (log ? log10(v) : v), fromRange = (x) => (log ? 10 ** x : x);
  const range = withSlider ? el("input", { type: "range", id, min: toRange(min), max: toRange(max), step: log ? 0.001 : step }) : null;
  const text = el("input", { type: "text", inputmode: "decimal", class: "value-input", id: withSlider ? null : id,
                             "aria-label": `${label} in ${unit}`, spellcheck: "false", autocomplete: "off" });
  let current = value;
  const show = (v) => {
    current = v;
    const shown = toText(v);
    text.value = format ? format(shown) : num(shown, digits(shown));
    if (range) {
      range.value = toRange(v);
      range.style.setProperty("--fill", `${100 * (toRange(v) - toRange(min)) / (toRange(max) - toRange(min))}%`);
    }
  };
  const commit = (v) => show(onInput(v) ?? v);
  range?.addEventListener("input", () => commit(fromRange(+range.value)));
  text.addEventListener("change", () => {
    const v = fromText(parseNumber(text.value));
    if (!isFinite(v)) { show(current); return; }
    commit(Math.min(max, Math.max(min, v)));
  });
  text.addEventListener("keydown", (e) => { if (e.key === "Enter") text.blur(); });
  text.addEventListener("focus", () => text.select());
  const row = el("div", { class: "field value-field" },
    el("label", { for: id }, label),
    el("span", { class: "value-box" }, text, el("span", { class: "unit" }, unit)),
    range, hint ? el("p", { class: "hint" }, hint) : null);
  row.set = (v) => { if (document.activeElement !== text) show(v); };
  show(value);
  return row;
}

// a typed number: "1.000.000" and "0,5" (German), also "0.5", "1e6" and "2 · 10⁻⁶" (as `number` writes it); a comma
// makes the dots thousands separators, as do several dots
function parseNumber(t) {
  t = t.replace(/[\s\u00a0]/g, "");
  const power = t.match(/^(.*?)[·×x*]10\^?([⁻⁺+\-]?)([⁰¹²³⁴⁵⁶⁷⁸⁹0-9]+)$/);
  if (power) {
    const e = [...power[3]].map((d) => (SUPERSCRIPT.includes(d) ? SUPERSCRIPT.indexOf(d) : +d)).join("");
    const sign = power[2] === "⁻" || power[2] === "-" ? -1 : 1;
    return (power[1] === "" ? 1 : parseNumber(power[1])) * 10 ** (sign * +e);
  }
  if (t.includes(",")) t = t.replace(/\./g, "").replace(",", ".");
  else if ((t.match(/\./g) || []).length > 1) t = t.replace(/\./g, "");
  return parseFloat(t);
}

// decimals for a position in mm: finer close to the source
const mmDigits = (mm) => (mm < 100 ? 3 : mm < 1000 ? 2 : 1);

function positionField({ label, range, value, onInput }) {
  return valueField({ label, min: range[0], max: range[1], value, unit: "mm", scale: 1000, digits: mmDigits, log: true, onInput });
}

function select({ label, options, value, onChange }) {
  const box = el("select", { onchange: (e) => onChange(e.target.value) },
                 ...options.map(([v, text]) => el("option", { value: v, selected: v === value }, text)));
  return el("div", { class: "field" }, el("label", {}, label), el("span"), box);
}

// a card: the parameter set's title (and its switch), its settings below; switched off, the settings are dimmed
function group(title, toggle, ...rows) {
  const card = el("div", { class: "subgroup" }, el("div", { class: "subgroup-head" }, el("span", {}, title), toggle?.button), ...rows);
  if (toggle) card.classList.toggle("off", !toggle.on);
  card.setOff = (off) => card.classList.toggle("off", off);
  return card;
}

// the card's switch: built before the card, so its change can dim the card
function cardSwitch(on, onChange) {
  const t = { on };
  t.button = switchButton({ label: "", checked: on, onChange: (v) => { t.on = v; t.card?.setOff(!v); onChange(v); } });
  t.button.setAttribute("aria-label", "Ein / Aus");
  return t;
}

function more(...rows) {
  return el("details", { class: "more" }, el("summary", {}, "Mehr"), el("div", { class: "more-body" }, ...rows));
}

let benchFresnelField = null;                               // follows the state while the detector drives
const sendLattice = (part) => sim.send("SetLattice", part);
const sendObject = (part) => sim.send("SetObject", part);

let latticeSlider = null, objectSlider = null;

function renderPanel() {
  const L = values.lattice, O = values.object, C = values.carpet;
  const carpet = scenario.id === "carpet";
  // the lattice upstream of the object plane (one order only): wherever both are in the beam or the plane is looked at,
  // and for the carpet's object scan
  const keepOrder = () => (L.on && (scenario.id === "both" || scenario.id === "lattice")) || (carpet && C.mode === "object");

  const latticePosition = () => {
    latticeSlider = positionField({ label: "Position", range: LATTICE_RANGE, value: L.z,
      onInput: (z) => {
        if (keepOrder()) z = Math.min(z, values.object.z / ORDER_GAP);
        L.z = z;
        sendLattice({ z });
        return z;
      } });
    return latticeSlider;
  };

  const latticeGroup = () => {
    const toggle = scenario.id === "both" ? cardSwitch(L.on, (on) => { L.on = on; sendLattice({ on }); }) : null;
    const card = group("Gitter", toggle,
      latticePosition(),
      more(
        select({ label: "Material", options: MATERIALS, value: L.material, onChange: (v) => { L.material = v; sendLattice({ material: v }); } }),
        valueField({ label: "Periode", min: 1e-6, max: 100e-6, step: 0.5e-6, value: L.period, unit: "µm", scale: 1e6, digits: () => 2,
                     onInput: (v) => { L.period = v; sendLattice({ period: v }); } }),
        valueField({ label: "Stegbreite (der Periode)", min: 0.05, max: 0.95, step: 0.01, value: L.duty, unit: "%", scale: 100, digits: () => 1,
                     onInput: (v) => { L.duty = v; sendLattice({ duty: v }); } }),
        valueField({ label: "Dicke", min: 0, max: 50e-6, step: 0.5e-6, value: L.thickness, unit: "µm", scale: 1e6, digits: () => 2,
                     onInput: (v) => { L.thickness = v; sendLattice({ thickness: v }); } }),
        segmented({ label: "Form", value: L.inverse ? "inverse" : "mesh",
                    options: [{ value: "mesh", label: "Netz" }, { value: "inverse", label: "Invers" }],
                    onChange: (v) => { L.inverse = v === "inverse"; sendLattice({ inverse: L.inverse }); } })));
    if (toggle) toggle.card = card;
    return card;
  };

  const objectPosition = (label = "Position") => {
    objectSlider = positionField({ label, range: OBJECT_RANGE, value: O.z,
      onInput: (z) => {
        if (keepOrder()) z = Math.max(z, values.lattice.z * ORDER_GAP);
        O.z = z;
        sendObject({ z });
        return z;
      } });
    return objectSlider;
  };

  const imageChoice = () => {
    const file = el("input", { type: "file", accept: "image/png,image/jpeg", hidden: true });
    file.addEventListener("change", () => { if (file.files[0]) loadPicture(file.files[0]); });
    const control = segmented({ label: "Bild", value: O.image,
      options: [{ value: "tiger", label: "Tiger" }, { value: "custom", label: "Eigenes Bild" }],
      onChange: (v) => {
        if (v === "custom") {
          if (!customImage || O.image === "custom") file.click();   // a click on the chosen one loads another
          if (!customImage) { markImage(O.image); return; }
        }
        O.image = v;
        sendObject({ image: v });
      } });
    control.append(file, el("p", { class: "hint" }, "PNG oder JPEG; Ihr Bild bleibt in Ihrem Browser."));
    imageControl = control;
    return control;
  };

  const objectGroup = () => {
    const toggle = scenario.id === "both" ? cardSwitch(O.on, (on) => { O.on = on; sendObject({ on }); }) : null;
    const card = group("Objekt", toggle,
      objectPosition(),
      imageChoice(),
      select({ label: "Material", options: [...MATERIALS, CUSTOM], value: O.material, onChange: (v) => {
        O.material = v;
        if (v === CUSTOM[0]) {
          // start from what the object was made of, at this energy
          if (lastState?.objectDelta > 0) { O.delta = lastState.objectDelta; O.beta = lastState.objectBeta; }
          sendObject({ material: v, delta: O.delta, beta: O.beta });
        } else {
          sendObject({ material: v });
        }
        renderPanel();
      } }),
      O.material === CUSTOM[0] ? valueField({ label: "δ", min: 1e-8, max: 1e-3, value: O.delta, unit: "· 10⁻⁶", scale: 1e6,
        digits: sigDigits, log: true, onInput: (v) => { O.delta = v; sendObject({ delta: v }); } }) : null,
      O.material === CUSTOM[0] ? valueField({ label: "β", min: 1e-11, max: 1e-4, value: O.beta, unit: "· 10⁻⁸", scale: 1e8,
        digits: sigDigits, log: true, hint: "n = 1 − δ + iβ, fest bei jeder Energie. Zum Vergleich bei 8\u00a0keV: Tantal δ\u00a0=\u00a040\u00a0·\u00a010⁻⁶, β\u00a0=\u00a0340\u00a0·\u00a010⁻⁸; Kohlenstoff δ\u00a0=\u00a07,2\u00a0·\u00a010⁻⁶, β\u00a0=\u00a01,2\u00a0·\u00a010⁻⁸.",
        onInput: (v) => { O.beta = v; sendObject({ beta: v }); } }) : null,
      valueField({ label: O.material === CUSTOM[0] ? "Dicke" : `Dicke (${materialName(O.material)})`, min: 0.01e-6, max: 20e-6, step: 0.1e-6, value: O.thickness, unit: "µm",
                   scale: 1e6, digits: () => 2, onInput: (v) => { O.thickness = v; sendObject({ thickness: v }); } }),
      valueField({ label: "Breite", min: 0.05e-3, max: 2e-3, step: 0.05e-3, value: O.width, unit: "mm", scale: 1e3, digits: () => 3,
                   onInput: (v) => { O.width = v; sendObject({ width: v }); } }),
      more(
        switchButton({ label: "Invertieren (Weiß ist Material)", checked: O.invert, onChange: (on) => { O.invert = on; sendObject({ invert: on }); } })));
    if (toggle) toggle.card = card;
    return card;
  };

  const B = values.bench;
  let fresnelField = null;
  const controls = {
    benchObject: () => group("Objekt", null,
      segmented({ label: "Art", value: B.kind,
        options: [{ value: "absorbing", label: "Absorbierend" }, { value: "phase", label: "Phase" }],
        onChange: (v) => {
          B.kind = v;
          B.strength = v === "phase" ? 1 : 0.6;
          sim.send("SetBenchObject", { kind: v, strength: B.strength });
          renderPanel();
        } }),
      B.kind === "phase"
        ? valueField({ label: "Phasenschub", min: 0, max: 2 * Math.PI, step: 0.05, value: B.strength, unit: "rad", digits: () => 2,
            onInput: (v) => { B.strength = v; sim.send("SetBenchObject", { strength: v }); } })
        : valueField({ label: "Absorption", min: 0, max: 1, step: 0.01, value: B.strength, unit: "%", scale: 100, digits: () => 0,
            onInput: (v) => { B.strength = v; sim.send("SetBenchObject", { strength: v }); } }),
      el("p", { class: "hint" }, "So viel an den schwarzen Stellen des Bildes, nichts an den weißen."),
      imageChoice(),
      more(switchButton({ label: "Invertieren (Weiß ist Objekt)", checked: O.invert, onChange: (on) => { O.invert = on; sendObject({ invert: on }); } }))),
    // the slider runs in 1/F (away from the object to the right), the field shows F
    fresnel: () => {
      fresnelField = valueField({ label: "Fresnelzahl F", min: 1 / F_MAX, max: 1 / F_MIN, value: 1 / B.fresnel, unit: "", log: true,
        toText: (v) => 1 / v, fromText: (x) => 1 / x, format: number,
        hint: "F = Δx²/(λz) pro Pixel: 10 am Objekt (Kontakt), um 1 Direktkontrast, ≪ 1 holographisch.",
        onInput: (v) => { B.fresnel = 1 / v; if (driving) setDriving(false, true); sim.send("SetFresnel", B.fresnel); } });
      benchFresnelField = fresnelField;
      return group("Detektor", null, fresnelField);
    },
    beam: () => group("Strahl", null,
      segmented({ label: "Quelle", value: values.source,
        options: [{ value: "kb", label: "KB-Fokus" }, { value: "waveguide", label: "Wellenleiter" }],
        onChange: (v) => { values.source = v; sim.send("SetSource", v); } }),
      valueField({ label: "Energie", min: 6, max: 13.8, step: 0.1, value: values.energyKeV, unit: "keV", digits: () => 2,
        onInput: (v) => { values.energyKeV = v; sim.send("SetEnergy", v); } })),
    lattice: latticeGroup,
    object: objectGroup,
    objectPlane: () => group("Objektebene", null, objectPosition(),
      el("p", { class: "hint" }, "Wo der linke Monitor hinschaut; das Objekt ist ausgefahren.")),
    detector: () => group("Detektor", null,
      valueField({ label: "Abstand", min: DETECTOR - 0.1, max: DETECTOR + 0.1, value: values.detectorZ, unit: "m", digits: () => 5,
        slider: false, hint: "Der Detektor steht fest; das Feld gleicht nur den Abstand an den des echten Versuchs an.",
        onInput: (v) => { values.detectorZ = v; sim.send("SetDetectorZ", v); } })),
    carpet: () => {
      const objectScan = C.mode === "object";
      const plane = objectScan ? null : C.at === "detector" ? values.detectorZ : O.z;
      const upper = objectScan ? values.detectorZ * 0.999 : plane * 0.999;
      const lower = Math.max(0.002, objectScan ? values.lattice.z : LATTICE_RANGE[0]);
      const fromField = positionField({ label: "Von", range: [lower, upper], value: Math.max(lower, Math.min(C.from, upper)),
        onInput: (z) => { C.from = Math.min(z, C.to * 0.98); sim.send("SetCarpet", { from: C.from }); return C.from; } });
      const toField = positionField({ label: "Bis", range: [lower, upper], value: Math.max(lower, Math.min(C.to, upper)),
        onInput: (z) => { C.to = Math.max(z, C.from * 1.02); sim.send("SetCarpet", { to: C.to }); return C.to; } });
      const cards = [group("Teppich", null,
        segmented({ label: "Es wandert", value: C.mode,
          options: [{ value: "object", label: "Objektebene" }, { value: "lattice", label: "Gitter" }],
          onChange: (v) => {
            C.mode = v;
            if (v === "object") { C.from = values.lattice.z; C.to = 5.2; values.object.z = Math.max(values.object.z, values.lattice.z * ORDER_GAP); }
            else { C.from = 0.3; C.to = Math.min(3, (C.at === "detector" ? values.detectorZ : values.object.z) * 0.95); }
            sim.send("SetCarpet", { mode: v, from: C.from, to: C.to });
            renderPanel();
          } }),
        objectScan ? null : segmented({ label: "Fest", value: C.at,
          options: [{ value: "object", label: "Objektebene" }, { value: "detector", label: "Detektor" }],
          onChange: (v) => {
            C.at = v;
            C.to = Math.min(C.to, (v === "detector" ? values.detectorZ : values.object.z) * 0.95);
            sim.send("SetCarpet", { at: v, to: C.to });
            renderPanel();
          } }),
        el("p", { class: "hint" }, objectScan ? "Bereich der Objektebene:" : "Bereich des Gitters:"),
        fromField, toField)];
      // the scanned element's position is the marker; the object plane is fixed in the lattice scan at the object
      if (objectScan || C.at === "object") {
        cards.push(group(objectScan ? "Objektebene (Marke)" : "Objektebene", null, objectPosition()));
      }
      return el("div", { class: "panel-section" }, ...cards);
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
  const monitor = carpet || scenario.id === "fresnel" ? null : segmented({ label: "Linker Monitor", value: values.objectMonitor,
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
  fresnel: [["fresnel", "Fresnelzahl"], ["regime", "Bereich"], ["benchWindow", "Fenster", true], ["compute", "Rechnung", true]],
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

const REGIMES = { contact: "Kontakt (Schattenbild)", edges: "Direktkontrast", holographic: "holographisch", farField: "Fernfeld" };

function showState(m) {
  if (m.tab === "fresnel") {
    const b = m.bench;
    set("fresnel", `F = ${number(b.fresnel)} `, small("pro Pixel"));
    set("regime", REGIMES[b.regime] ?? b.regime);
    set("benchWindow", `${num(b.windowWidth, 1)} `, small("Objektbreiten"));
    set("compute", m.preview ? `${num(m.computeMs)} ms, Vorschau` : `${num(m.computeMs)} ms`);
    if (scenario.id === "fresnel") {
      values.bench.fresnel = b.fresnel;
      benchFresnelField?.set(1 / b.fresnel);
      if (driving && !b.driving) setDriving(false, false);
    }
    return;
  }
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
