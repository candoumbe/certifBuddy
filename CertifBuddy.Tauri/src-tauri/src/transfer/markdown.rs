use super::diagnostics::{DeckError, DeckResult};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum MarkdownKind {
    Text,
    Code,
    Reference,
    ListMarker,
}

/// Port of `DeckMarkdownToken`; `start` and `length` count characters.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct MarkdownToken {
    pub kind: MarkdownKind,
    pub value: String,
    pub start: usize,
    pub length: usize,
    pub bold: bool,
    pub italic: bool,
}

const ESCAPABLE: &str = "!\"#$%&'()*+,-./:;<=>?@[\\]^_`{|}~";

fn escapable(character: char) -> bool {
    ESCAPABLE.contains(character)
}

fn malformed() -> DeckError {
    DeckError::invalid("MARKDOWN_REFERENCE_MALFORMED", "référence d’élément mal formée", None)
}

/// Finds `}}` entirely inside `[from, end)`, like `IndexOf("}}", from, end - from)`.
fn find_close(text: &[char], from: usize, end: usize) -> Option<usize> {
    (from..end.saturating_sub(1)).find(|&index| text[index] == '}' && text[index + 1] == '}')
}

/// Port of `DeckMarkdown.Parse`.
pub fn parse(text: Option<&str>) -> DeckResult<Vec<MarkdownToken>> {
    let mut tokens = Vec::new();
    if let Some(text) = text {
        let characters: Vec<char> = text.chars().collect();
        parse_range(&characters, 0, characters.len(), &mut tokens, false, false, 0)?;
    }
    Ok(tokens)
}

/// Port of `DeckMarkdown.HasVisibleText`.
pub fn has_visible_text(text: Option<&str>) -> DeckResult<bool> {
    Ok(parse(text)?.iter().any(|token| {
        matches!(token.kind, MarkdownKind::Text | MarkdownKind::Code) && !token.value.trim().is_empty()
    }))
}

fn slice(text: &[char], start: usize, end: usize) -> String {
    text[start..end].iter().collect()
}

#[allow(clippy::too_many_arguments)]
fn parse_range(
    text: &[char],
    start: usize,
    end: usize,
    tokens: &mut Vec<MarkdownToken>,
    bold: bool,
    italic: bool,
    depth: usize,
) -> DeckResult<()> {
    let mut index = start;
    while index < end {
        let token_start = index;
        let mut kind = MarkdownKind::Text;
        let value: String;
        if text[index] == '\\' && index + 1 < end && escapable(text[index + 1]) {
            if index + 2 < end && text[index + 1] == '{' && text[index + 2] == '{' {
                match find_close(text, index + 3, end) {
                    Some(close) => {
                        index = close + 2;
                        value = slice(text, token_start + 1, index);
                    }
                    None => {
                        // An escaped opener cannot introduce a reference.
                        index += 3;
                        value = "{{".into();
                    }
                }
            } else {
                value = text[index + 1].to_string();
                index += 2;
            }
        } else if text[index] == '`' {
            if let Some((code_end, code)) = try_read_code(text, index, end) {
                kind = MarkdownKind::Code;
                index = code_end;
                value = code;
            } else {
                while index < end && text[index] == '`' {
                    index += 1;
                }
                value = slice(text, token_start, index);
            }
        } else if index + 1 < end && text[index] == '{' && text[index + 1] == '{' {
            let close = find_close(text, index + 2, end).ok_or_else(malformed)?;
            if text[index..close].iter().any(|character| matches!(character, '\r' | '\n')) {
                return Err(malformed());
            }
            kind = MarkdownKind::Reference;
            value = slice(text, index + 2, close);
            index = close + 2;
        } else if index + 1 < end && text[index] == '}' && text[index + 1] == '}' {
            return Err(malformed());
        } else if text[index] == '*' && depth < 32 {
            if let Some((marker_length, emphasis_end)) = try_read_emphasis(text, index, end) {
                parse_range(
                    text,
                    index + marker_length,
                    emphasis_end,
                    tokens,
                    bold || marker_length == 2,
                    italic || marker_length == 1,
                    depth + 1,
                )?;
                index = emphasis_end + marker_length;
                continue;
            }
            value = text[index].to_string();
            index += 1;
        } else if let Some((marker_end, marker)) = (index == 0 || matches!(text[index - 1], '\r' | '\n'))
            .then(|| try_read_list_marker(text, index, end))
            .flatten()
        {
            kind = MarkdownKind::ListMarker;
            index = marker_end;
            value = marker;
        } else {
            value = text[index].to_string();
            index += 1;
        }

        if kind == MarkdownKind::Text {
            if let Some(previous) = tokens.last_mut() {
                // Keep text runs bounded without repeatedly copying a growing string.
                if previous.kind == MarkdownKind::Text
                    && previous.start + previous.length == token_start
                    && previous.bold == bold
                    && previous.italic == italic
                    && previous.length < 256
                {
                    previous.value.push_str(&value);
                    previous.length = index - previous.start;
                    continue;
                }
            }
        }
        tokens.push(MarkdownToken {
            kind,
            value,
            start: token_start,
            length: index - token_start,
            bold,
            italic,
        });
    }
    Ok(())
}

fn try_read_code(text: &[char], start: usize, end: usize) -> Option<(usize, String)> {
    let mut delimiter_end = start;
    while delimiter_end < end && text[delimiter_end] == '`' {
        delimiter_end += 1;
    }
    let length = delimiter_end - start;
    let mut index = delimiter_end;
    while index < end && !matches!(text[index], '\r' | '\n') {
        if text[index] != '`' {
            index += 1;
            continue;
        }
        let mut run_end = index;
        while run_end < end && text[run_end] == '`' {
            run_end += 1;
        }
        if run_end - index == length {
            return Some((run_end, slice(text, delimiter_end, index)));
        }
        if run_end - index > length {
            break;
        }
        index = run_end;
    }
    None
}

fn try_read_emphasis(text: &[char], start: usize, end: usize) -> Option<(usize, usize)> {
    let length = if start + 1 < end && text[start + 1] == '*' { 2 } else { 1 };
    let mut index = start + length;
    while index < end {
        if text[index] == '\\' && index + 1 < end && escapable(text[index + 1]) {
            index += 1;
        } else if text[index] == '`' {
            if let Some((code_end, _)) = try_read_code(text, index, end) {
                index = code_end - 1;
            }
        } else if text[index] == '*'
            && index > start + length
            && (length == 1 || (index + 1 < end && text[index + 1] == '*'))
        {
            return Some((length, index));
        }
        index += 1;
    }
    None
}

fn try_read_list_marker(text: &[char], start: usize, end: usize) -> Option<(usize, String)> {
    if text[start] == '-' && start + 1 < end && text[start + 1] == ' ' {
        return Some((start + 2, "• ".into()));
    }
    let mut index = start;
    while index < end && text[index].is_ascii_digit() {
        index += 1;
    }
    (index > start && index + 1 < end && text[index] == '.' && text[index + 1] == ' ')
        .then(|| (index + 2, slice(text, start, index + 2)))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn values(tokens: &[MarkdownToken]) -> String {
        tokens.iter().map(|token| token.value.as_str()).collect()
    }

    #[test]
    fn escapes_markdown_punctuation_and_custom_references() {
        let tokens = parse(Some(r"\*literal\* \*\*bold\*\* \`code\` \{{missing}} \\ \x")).unwrap();
        assert_eq!(values(&tokens), r"*literal* **bold** `code` {{missing}} \ \x");
        assert!(tokens.iter().all(|token| token.kind == MarkdownKind::Text && !token.bold && !token.italic));
        assert_eq!(parse(Some("- item")).unwrap()[0].kind, MarkdownKind::ListMarker);
        assert_eq!(parse(Some(r"\- item")).unwrap()[0].kind, MarkdownKind::Text);
        assert_eq!(values(&parse(Some(r"1\. item")).unwrap()), "1. item");
    }

    #[test]
    fn code_is_literal_and_allows_shorter_backtick_sequences() {
        let tokens = parse(Some(r"**bold** *italic* ``a `tick` **plain** \* {{missing}} {{broken``")).unwrap();
        let code: Vec<_> = tokens.iter().filter(|token| token.kind == MarkdownKind::Code).collect();
        assert_eq!(code.len(), 1);
        assert_eq!(code[0].value, r"a `tick` **plain** \* {{missing}} {{broken");
        assert!(!code[0].bold && !code[0].italic);
        assert!(!tokens.iter().any(|token| token.kind == MarkdownKind::Reference));
        assert!(tokens.iter().any(|token| token.value == "bold" && token.bold));
        assert!(tokens.iter().any(|token| token.value == "italic" && token.italic));
    }

    #[test]
    fn code_uses_matching_longer_delimiters() {
        for (source, expected) in [
            ("`**literal** {{unknown}}`", "**literal** {{unknown}}"),
            ("``a ` b``", "a ` b"),
            ("```a `` b ` c```", "a `` b ` c"),
        ] {
            let tokens = parse(Some(source)).unwrap();
            assert_eq!(tokens.len(), 1);
            assert_eq!(tokens[0].kind, MarkdownKind::Code);
            assert_eq!(tokens[0].value, expected);
        }
    }

    #[test]
    fn code_cannot_cross_lines_and_fences_remain_literal() {
        let tokens = parse(Some("`first\nsecond`\n```\n*italic*\n```")).unwrap();
        assert!(!tokens.iter().any(|token| token.kind == MarkdownKind::Code));
        assert!(tokens.iter().any(|token| token.value == "italic" && token.italic));
        assert!(parse(Some("`first\n{{missing")).is_err());
    }

    #[test]
    fn escaped_backslash_does_not_escape_following_reference() {
        let tokens = parse(Some(r"\\{{ID}}")).unwrap();
        assert_eq!(tokens[0].value, r"\");
        assert_eq!(tokens[1].kind, MarkdownKind::Reference);
        assert_eq!(tokens[1].value, "ID");
    }
}
