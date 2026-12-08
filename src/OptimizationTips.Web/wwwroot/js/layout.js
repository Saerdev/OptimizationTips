// Draggable divider between the lesson text and the code workbench.
// The text column's share of the width lives in the CSS variable --prose-width on <html>,
// so it applies to every lesson page and survives navigation; it is saved in localStorage.

const KEY = "hotpath.proseWidth";
const MIN = 20, MAX = 65, DEFAULT = 40; // percent of the lesson grid's width

function apply(percent) {
  document.documentElement.style.setProperty("--prose-width", `${percent}%`);
}

function clamp(p) {
  return Math.min(MAX, Math.max(MIN, p));
}

function current() {
  const v = parseFloat(document.documentElement.style.getPropertyValue("--prose-width"));
  return Number.isFinite(v) ? v : DEFAULT;
}

function save(p) {
  try { localStorage.setItem(KEY, String(p)); } catch { /* private mode */ }
}

try {
  const saved = parseFloat(localStorage.getItem(KEY));
  if (Number.isFinite(saved)) apply(clamp(saved));
} catch { /* private mode */ }

document.addEventListener("pointerdown", e => {
  const splitter = e.target.closest?.(".splitter");
  if (!splitter || e.button !== 0) return;
  const grid = splitter.parentElement;
  e.preventDefault();
  splitter.setPointerCapture(e.pointerId);
  document.body.classList.add("resizing");

  const move = ev => {
    const rect = grid.getBoundingClientRect();
    apply(clamp(((ev.clientX - rect.left) / rect.width) * 100));
  };
  const up = () => {
    splitter.removeEventListener("pointermove", move);
    splitter.removeEventListener("pointerup", up);
    splitter.removeEventListener("pointercancel", up);
    document.body.classList.remove("resizing");
    save(current());
  };
  splitter.addEventListener("pointermove", move);
  splitter.addEventListener("pointerup", up);
  splitter.addEventListener("pointercancel", up);
});

// Called by the home page once the lesson groups have rendered, so /#intermediate lands on its section.
window.hotPathScrollToHash = () => {
  const id = decodeURIComponent(location.hash.slice(1));
  if (id) document.getElementById(id)?.scrollIntoView();
};

document.addEventListener("dblclick", e => {
  if (!e.target.closest?.(".splitter")) return;
  apply(DEFAULT);
  save(DEFAULT);
});

document.addEventListener("keydown", e => {
  if (!e.target.classList?.contains("splitter")) return;
  const step = e.shiftKey ? 10 : 2;
  let p = current();
  if (e.key === "ArrowLeft") p -= step;
  else if (e.key === "ArrowRight") p += step;
  else if (e.key === "Home") p = MIN;
  else if (e.key === "End") p = MAX;
  else return;
  e.preventDefault();
  p = clamp(p);
  apply(p);
  save(p);
  e.target.setAttribute("aria-valuenow", String(Math.round(p)));
});
