// A lightweight code editor: a transparent <textarea> over a highlighted <pre>.
// No dependencies, works offline, and keeps native undo/redo, selection and IME input.
import { highlight } from "./highlight.js";

const INDENT = "    ";
const editors = new WeakMap();

export function createEditor(host, options, dotnetRef) {
  host.innerHTML = `
    <div class="ed-scroller">
      <div class="ed-gutter" aria-hidden="true"></div>
      <div class="ed-body">
        <pre class="ed-highlight" aria-hidden="true"></pre>
        <textarea class="ed-input" spellcheck="false" autocapitalize="off" autocomplete="off"
                  wrap="off" aria-label="Code editor"></textarea>
      </div>
    </div>`;
  const textarea = host.querySelector("textarea");
  const pre = host.querySelector("pre");
  const gutter = host.querySelector(".ed-gutter");
  const state = { textarea, pre, gutter, language: options.language, markers: new Set(), lineCount: 0 };
  editors.set(host, state);

  textarea.readOnly = !!options.readOnly;
  textarea.addEventListener("input", () => {
    render(state);
    dotnetRef?.invokeMethodAsync("OnEdited");
  });
  textarea.addEventListener("keydown", (e) => onKeyDown(e, state, dotnetRef));
  setValue(host, options.value ?? "", options.language);
}

export function setValue(host, value, language) {
  const state = editors.get(host);
  if (!state) return;
  if (language) state.language = language;
  state.textarea.value = value;
  state.markers = new Set();
  render(state);
}

export function getValue(host) {
  return editors.get(host)?.textarea.value ?? "";
}

export function setMarkers(host, lines) {
  const state = editors.get(host);
  if (!state) return;
  state.markers = new Set(lines);
  state.lineCount = -1; // force gutter rebuild
  render(state);
}

export function focus(host) {
  editors.get(host)?.textarea.focus();
}

function render(state) {
  const value = state.textarea.value;
  // The trailing newline keeps the <pre> as tall as the textarea when the last line is empty.
  state.pre.innerHTML = highlight(value, state.language) + "\n";
  const lines = value.split("\n").length;
  if (lines !== state.lineCount) {
    state.lineCount = lines;
    let html = "";
    for (let i = 1; i <= lines; i++) {
      html += state.markers.has(i) ? `<div class="ed-error">${i}</div>` : `<div>${i}</div>`;
    }
    state.gutter.innerHTML = html;
  }
}

function insert(textarea, text) {
  // execCommand keeps the browser's undo stack intact; setRangeText is the fallback.
  if (!document.execCommand("insertText", false, text)) {
    textarea.setRangeText(text, textarea.selectionStart, textarea.selectionEnd, "end");
    textarea.dispatchEvent(new Event("input"));
  }
}

function onKeyDown(e, state, dotnetRef) {
  const ta = state.textarea;
  if ((e.ctrlKey || e.metaKey) && e.key === "Enter") {
    e.preventDefault();
    dotnetRef?.invokeMethodAsync("OnRunShortcut");
    return;
  }
  if (ta.readOnly) return;
  const { selectionStart: start, selectionEnd: end, value } = ta;

  if (e.key === "Tab") {
    e.preventDefault();
    const lineStart = value.lastIndexOf("\n", start - 1) + 1;
    if (start === end && !e.shiftKey) {
      insert(ta, INDENT.slice((start - lineStart) % INDENT.length));
      return;
    }
    // Indent or outdent every selected line.
    const blockEnd = end > start && value[end - 1] === "\n" ? end - 1 : end;
    const lineEnd = value.indexOf("\n", blockEnd);
    const block = value.slice(lineStart, lineEnd === -1 ? value.length : lineEnd);
    const changed = block
      .split("\n")
      .map((line) => (e.shiftKey ? line.replace(/^( {1,4}|\t)/, "") : INDENT + line))
      .join("\n");
    ta.setSelectionRange(lineStart, lineStart + block.length);
    insert(ta, changed);
    ta.setSelectionRange(lineStart, lineStart + changed.length);
    return;
  }

  if (e.key === "Enter" && !e.shiftKey && !e.altKey) {
    e.preventDefault();
    const lineStart = value.lastIndexOf("\n", start - 1) + 1;
    const indent = /^[ \t]*/.exec(value.slice(lineStart, start))[0];
    const before = value.slice(lineStart, start).trimEnd();
    const after = value.slice(end).match(/^[ \t]*(\S?)/)[1];
    if (before.endsWith("{") && after === "}") {
      // Between braces: open an indented line and put the closing brace below it.
      insert(ta, `\n${indent}${INDENT}\n${indent}`);
      const caret = start + 1 + indent.length + INDENT.length;
      ta.setSelectionRange(caret, caret);
    } else {
      insert(ta, "\n" + indent + (/[{(\[]$/.test(before) ? INDENT : ""));
    }
    return;
  }

  if (e.key === "}" && start === end) {
    // Typing a closing brace on an otherwise blank line outdents it.
    const lineStart = value.lastIndexOf("\n", start - 1) + 1;
    const lead = value.slice(lineStart, start);
    if (/^ {4,}$/.test(lead)) {
      e.preventDefault();
      ta.setSelectionRange(start - INDENT.length, start);
      insert(ta, "}");
    }
  }
}
