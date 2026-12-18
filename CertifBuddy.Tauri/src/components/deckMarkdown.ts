/** Port of CertifBuddy.Core/DeckMarkdown.cs. */
export type MarkdownKind = "text" | "code" | "reference" | "listMarker";

export type MarkdownToken = {
  kind: MarkdownKind;
  value: string;
  start: number;
  length: number;
  bold: boolean;
  italic: boolean;
};

const ESCAPABLE = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

function tryReadCode(text: string, start: number, end: number): { codeEnd: number; value: string } | null {
  let delimiterEnd = start;
  while (delimiterEnd < end && text[delimiterEnd] === "`") delimiterEnd++;
  const length = delimiterEnd - start;
  for (let index = delimiterEnd; index < end && text[index] !== "\r" && text[index] !== "\n"; index++) {
    if (text[index] !== "`") continue;
    let runEnd = index;
    while (runEnd < end && text[runEnd] === "`") runEnd++;
    if (runEnd - index === length) return { codeEnd: runEnd, value: text.slice(delimiterEnd, index) };
    if (runEnd - index > length) break;
    index = runEnd - 1;
  }
  return null;
}

function tryReadEmphasis(text: string, start: number, end: number): { length: number; close: number } | null {
  const length = start + 1 < end && text[start + 1] === "*" ? 2 : 1;
  for (let index = start + length; index < end; index++) {
    if (text[index] === "\\" && index + 1 < end && ESCAPABLE.includes(text[index + 1])) {
      index++;
    } else if (text[index] === "`") {
      const code = tryReadCode(text, index, end);
      if (code) index = code.codeEnd - 1;
    } else if (text[index] === "*" && index > start + length && (length === 1 || (index + 1 < end && text[index + 1] === "*"))) {
      return { length, close: index };
    }
  }
  return null;
}

function tryReadListMarker(text: string, start: number, end: number): { markerEnd: number; value: string } | null {
  if (text[start] === "-" && start + 1 < end && text[start + 1] === " ") return { markerEnd: start + 2, value: "• " };
  let index = start;
  while (index < end && text[index] >= "0" && text[index] <= "9") index++;
  if (index > start && index + 1 < end && text[index] === "." && text[index + 1] === " ") {
    return { markerEnd: index + 2, value: text.slice(start, index + 2) };
  }
  return null;
}

export class MarkdownError extends Error {}

function parseRange(text: string, start: number, end: number, tokens: MarkdownToken[], bold: boolean, italic: boolean, depth: number) {
  for (let index = start; index < end; ) {
    const tokenStart = index;
    let kind: MarkdownKind = "text";
    let value: string;
    if (text[index] === "\\" && index + 1 < end && ESCAPABLE.includes(text[index + 1])) {
      if (index + 2 < end && text[index + 1] === "{" && text[index + 2] === "{") {
        const close = text.slice(0, end).indexOf("}}", index + 3);
        if (close >= 0) {
          index = close + 2;
          value = text.slice(tokenStart + 1, index);
        } else {
          index += 3;
          value = "{{";
        }
      } else {
        value = text[index + 1];
        index += 2;
      }
    } else if (text[index] === "`") {
      const code = tryReadCode(text, index, end);
      if (code) {
        kind = "code";
        value = code.value;
        index = code.codeEnd;
      } else {
        while (index < end && text[index] === "`") index++;
        value = text.slice(tokenStart, index);
      }
    } else if (index + 1 < end && text[index] === "{" && text[index + 1] === "{") {
      const close = text.slice(0, end).indexOf("}}", index + 2);
      if (close < 0 || /[\r\n]/.test(text.slice(index, close))) throw new MarkdownError("référence d’élément mal formée");
      kind = "reference";
      value = text.slice(index + 2, close);
      index = close + 2;
    } else if (index + 1 < end && text[index] === "}" && text[index + 1] === "}") {
      throw new MarkdownError("référence d’élément mal formée");
    } else if (text[index] === "*" && depth < 32 && tryReadEmphasis(text, index, end)) {
      const emphasis = tryReadEmphasis(text, index, end)!;
      parseRange(text, index + emphasis.length, emphasis.close, tokens, bold || emphasis.length === 2, italic || emphasis.length === 1, depth + 1);
      index = emphasis.close + emphasis.length;
      continue;
    } else if ((index === 0 || text[index - 1] === "\r" || text[index - 1] === "\n") && tryReadListMarker(text, index, end)) {
      const marker = tryReadListMarker(text, index, end)!;
      kind = "listMarker";
      value = marker.value;
      index = marker.markerEnd;
    } else {
      value = text[index++];
    }
    const previous = tokens[tokens.length - 1];
    if (
      kind === "text" &&
      previous?.kind === "text" &&
      previous.start + previous.length === tokenStart &&
      previous.bold === bold &&
      previous.italic === italic &&
      previous.length < 256
    ) {
      tokens[tokens.length - 1] = { ...previous, value: previous.value + value, length: index - previous.start };
      continue;
    }
    tokens.push({ kind, value, start: tokenStart, length: index - tokenStart, bold, italic });
  }
}

export function parseMarkdown(text: string | null | undefined): MarkdownToken[] {
  const tokens: MarkdownToken[] = [];
  if (text) parseRange(text, 0, text.length, tokens, false, false, 0);
  return tokens;
}

export function hasVisibleText(text: string | null | undefined): boolean {
  return parseMarkdown(text).some((token) => (token.kind === "text" || token.kind === "code") && token.value.trim().length > 0);
}
