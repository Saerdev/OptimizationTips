// Tiny dependency-free syntax highlighter for C# and JavaScript. It only needs to be good
// enough to make lesson code readable; it never has to understand the program.

const CSHARP_KEYWORDS = new Set(("abstract as async await base bool break byte case catch char checked class const continue " +
  "decimal default delegate do double else enum event explicit extern false finally fixed float for foreach get goto if " +
  "implicit in init int interface internal is lock long nameof namespace new null object operator out override params " +
  "private protected public readonly record ref required return sbyte sealed set short sizeof stackalloc static string struct " +
  "switch this throw true try typeof uint ulong unchecked unsafe ushort using var virtual void volatile when where while with yield scoped nint nuint dynamic").split(" "));

const JS_KEYWORDS = new Set(("async await break case catch class const continue debugger default delete do else export extends " +
  "false finally for function if import in instanceof let new null of return static super switch this throw true try typeof " +
  "undefined var void while with yield").split(" "));

const TOKEN = new RegExp([
  String.raw`(?<comment>\/\/[^\n]*|\/\*[\s\S]*?(?:\*\/|$))`,
  String.raw`(?<string>\$?@"(?:[^"]|"")*"|\$?"""[\s\S]*?"""|\$?"(?:[^"\\\n]|\\.)*"?|'(?:[^'\\\n]|\\.)*'?|\x60(?:[^\x60\\]|\\[\s\S])*\x60?)`,
  String.raw`(?<number>\b(?:0[xX][\da-fA-F_]+|0[bB][01_]+|\d[\d_]*(?:\.\d[\d_]*)?(?:[eE][+-]?\d+)?)(?:UL|ul|[mMfFdDlLuUn])?\b)`,
  String.raw`(?<word>[A-Za-z_$][\w$]*)`,
].join("|"), "g");

function escapeHtml(text) {
  return text.replace(/[&<>]/g, (c) => (c === "&" ? "&amp;" : c === "<" ? "&lt;" : "&gt;"));
}

export function highlight(code, language) {
  const keywords = language === "javascript" || language === "js" ? JS_KEYWORDS : CSHARP_KEYWORDS;
  const isCSharp = keywords === CSHARP_KEYWORDS;
  let html = "";
  let last = 0;
  for (const match of code.matchAll(TOKEN)) {
    const { comment, string, number, word } = match.groups;
    html += escapeHtml(code.slice(last, match.index));
    last = match.index + match[0].length;
    let cls = null;
    if (comment !== undefined) cls = "tok-comment";
    else if (string !== undefined) cls = "tok-string";
    else if (number !== undefined) cls = "tok-number";
    else if (word !== undefined) {
      const next = code.slice(last).match(/^\s*(\(|<[\w\s,<>\[\]?]*>\s*\()/);
      if (keywords.has(word)) cls = "tok-keyword";
      else if (next) cls = "tok-function";
      else if (/^[A-Z]/.test(word) && (isCSharp || /[a-z]/.test(word))) cls = "tok-type";
    }
    const text = escapeHtml(match[0]);
    html += cls ? `<span class="${cls}">${text}</span>` : text;
  }
  return html + escapeHtml(code.slice(last));
}

/** Draws a line diff: [{ kind: "same" | "added" | "removed", text, oldLine, newLine }]. */
export function renderDiff(root, lines, language) {
  if (!root) return;
  const sign = { added: "+", removed: "-", same: " " };
  root.innerHTML = lines
    .map((l) =>
      `<div class="diff-line diff-${l.kind}"><span class="diff-num">${l.oldLine ?? ""}</span>` +
      `<span class="diff-num">${l.newLine ?? ""}</span><span class="diff-sign">${sign[l.kind]}</span>` +
      `<span class="code">${highlight(l.text, language) || " "}</span></div>`)
    .join("");
}

/** Highlights every fenced code block rendered from markdown inside `root`. */
export function highlightBlocks(root) {
  if (!root) return;
  for (const block of root.querySelectorAll("pre > code[class*='language-']")) {
    if (block.dataset.highlighted) continue;
    const lang = /language-(\w+)/.exec(block.className)?.[1] ?? "csharp";
    block.innerHTML = highlight(block.textContent, lang);
    block.dataset.highlighted = "1";
  }
}
