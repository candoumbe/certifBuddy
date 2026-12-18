use super::diagnostics::{DeckError, DeckResult};
use super::markdown::{MarkdownKind, MarkdownToken};
use crate::core::identifiers::is_valid_identifier;

/// Port of `DeckText.NormalizeInput`.
pub fn normalize_input(text: &str) -> String {
    let text = text.replace("\r\n", "\n").replace('\r', "\n");
    text.strip_suffix('\n').map(str::to_owned).unwrap_or(text)
}

/// Port of `DeckText.Escape`: makes literal text safe for the deck Markdown subset.
pub fn escape(text: &str, keep_lists: bool, slots: bool) -> DeckResult<String> {
    let mut output = String::with_capacity(text.len() + 16);
    let parts = split_slots(text, slots)?;
    let mut line_start = true;
    for (part_index, (segment, is_slot)) in parts.iter().enumerate() {
        if *is_slot {
            output.push_str("{{");
            output.push_str(segment);
            output.push_str("}}");
            line_start = false;
            continue;
        }
        if part_index + 1 < parts.len() && segment.ends_with('{') {
            return Err(DeckError::invalid(
                "TEXT_SLOT_BRACE_CONFLICT",
                "Une accolade ouvrante précède directement un trou. Ajoutez une espace avant le marqueur ⟦id⟧.",
                None,
            ));
        }
        let characters: Vec<char> = segment.chars().collect();
        let mut index = 0;
        while index < characters.len() {
            let at_line_start = if index == 0 { line_start } else { characters[index - 1] == '\n' };
            if at_line_start && !keep_lists {
                if characters[index] == '-' && characters.get(index + 1) == Some(&' ') {
                    output.push('\\');
                } else if let Some(length) = ordered_marker(&characters, index) {
                    output.extend(&characters[index..index + length - 2]);
                    output.push_str("\\. ");
                    index += length;
                    continue;
                }
            }
            let character = characters[index];
            let paired_brace = matches!(character, '{' | '}')
                && ((index > 0 && characters[index - 1] == character)
                    || characters.get(index + 1) == Some(&character));
            if matches!(character, '\\' | '*' | '`') || paired_brace {
                output.push('\\');
            }
            output.push(character);
            index += 1;
        }
        if let Some(last) = characters.last() {
            line_start = *last == '\n';
        }
    }
    Ok(output)
}

/// `[0-9]+\. ` anchored at `index`; returns the marker length.
fn ordered_marker(characters: &[char], index: usize) -> Option<usize> {
    let mut end = index;
    while end < characters.len() && characters[end].is_ascii_digit() {
        end += 1;
    }
    (end > index && characters.get(end) == Some(&'.') && characters.get(end + 1) == Some(&' '))
        .then_some(end + 2 - index)
}

/// Port of `DeckText.Code`: wraps each line in inline code, keeping slots outside the code.
pub fn code(text: &str, tab_size: usize, slots: bool) -> DeckResult<String> {
    if tab_size > 16 {
        return Err(DeckError::invalid("TEXT_INVALID", "tabSize", None));
    }
    let lines = text
        .split('\n')
        .map(|line| {
            let mut line = line.to_owned();
            if tab_size > 0 && line.contains('\t') {
                let mut expanded = String::new();
                let mut length = 0usize;
                for character in line.chars() {
                    if character == '\t' {
                        let spaces = tab_size - length % tab_size;
                        expanded.extend(std::iter::repeat_n(' ', spaces));
                        length += spaces;
                    } else {
                        expanded.push(character);
                        length += character.len_utf16();
                    }
                }
                line = expanded;
            }
            Ok(split_slots(&line, slots)?
                .into_iter()
                .map(|(part, is_slot)| if is_slot { format!("{{{{{part}}}}}") } else { inline_code(&part) })
                .collect::<String>())
        })
        .collect::<DeckResult<Vec<_>>>()?;
    Ok(lines.join("\n"))
}

/// Port of `DeckText.Display`.
pub fn display(tokens: &[MarkdownToken]) -> String {
    tokens
        .iter()
        .map(|token| {
            if token.kind == MarkdownKind::Reference {
                format!("⟦{}⟧", token.value.to_uppercase())
            } else {
                token.value.clone()
            }
        })
        .collect()
}

fn inline_code(content: &str) -> String {
    if content.is_empty() {
        return String::new();
    }
    let mut longest = 0;
    let mut run = 0;
    for character in content.chars() {
        run = if character == '`' { run + 1 } else { 0 };
        longest = longest.max(run);
    }
    let delimiter = "`".repeat(longest + 1);
    format!(
        "{delimiter}{}{content}{}{delimiter}",
        if content.starts_with('`') { " " } else { "" },
        if content.ends_with('`') { " " } else { "" }
    )
}

fn split_slots(text: &str, slots: bool) -> DeckResult<Vec<(String, bool)>> {
    if !slots {
        return Ok(vec![(text.to_owned(), false)]);
    }
    let characters: Vec<char> = text.chars().collect();
    let mut parts = Vec::new();
    let mut index = 0;
    while index < characters.len() {
        let Some(start) = (index..characters.len()).find(|&position| characters[position] == '⟦') else {
            parts.push((characters[index..].iter().collect(), false));
            break;
        };
        let close = (start + 1..characters.len()).find(|&position| characters[position] == '⟧');
        let Some(close) = close.filter(|&close| {
            is_valid_identifier(&characters[start + 1..close].iter().collect::<String>())
        }) else {
            return Err(DeckError::invalid(
                "MARKDOWN_REFERENCE_MALFORMED",
                "Marqueur de trou incomplet ou identifiant invalide : utilisez ⟦id⟧.",
                None,
            ));
        };
        if start > index {
            parts.push((characters[index..start].iter().collect(), false));
        }
        parts.push((characters[start + 1..close].iter().collect(), true));
        index = close + 1;
    }
    Ok(parts)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::transfer::markdown::parse;

    fn assert_literal(source: &str) {
        let escaped = escape(source, false, false).unwrap();
        let tokens = parse(Some(&escaped)).unwrap();
        assert!(
            tokens.iter().all(|token| token.kind == MarkdownKind::Text && !token.bold && !token.italic),
            "Unexpected formatting for {source:?}"
        );
        assert_eq!(display(&tokens), source, "Literal changed: {source:?}");
    }

    #[test]
    fn escape_preserves_known_and_random_literal_strings() {
        for source in [
            "${{ parameters.env }}",
            "SELECT * FROM Logs WHERE Level = '*'",
            r"C:\Users\*\AppData",
            "Get-Item `\n  -Path C:\\",
            "- pas une puce\n2026. pas une liste",
            "a } b }} c {{ d { e",
            "{\"a\":{\"b\":1}}",
            "**gras** *italique* `code`",
            r"\{{ID}} et \\",
            "x\n\n- y\n10. z",
            "x {⟦a⟧",
        ] {
            assert_literal(source);
        }
        let alphabet: Vec<char> = "ab 1.-*`\\{}\n_[]#>|~é".chars().collect();
        let mut seed: u64 = 1234;
        let mut next = |bound: usize| {
            seed = seed.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
            ((seed >> 33) as usize) % bound
        };
        for _ in 0..20_000 {
            let length = next(25);
            let source: String = (0..length).map(|_| alphabet[next(alphabet.len())]).collect();
            assert_literal(&source);
        }
    }

    #[test]
    fn code_reference_cases_and_backtick_only_lines_remain_literal() {
        for (source, expected) in [
            ("az group create -n rg-demo", "az group create -n rg-demo"),
            ("    -Name 'vm01' `x", "    -Name 'vm01' `x"),
            ("x = a * b", "x = a * b"),
            ("{{ not a ref }}", "{{ not a ref }}"),
            ("a `` b", "a `` b"),
            ("- item", "- item"),
            ("1. item", "1. item"),
            (r"C:\Temp\*", r"C:\Temp\*"),
            ("`start", " `start"),
            ("end `", "end ` "),
            ("`", " ` "),
            ("`````", " ````` "),
            ("   ", "   "),
        ] {
            let tokens = parse(Some(&code(source, 0, false).unwrap())).unwrap();
            assert!(tokens.iter().all(|token| token.kind == MarkdownKind::Code), "{source}");
            assert_eq!(display(&tokens), expected);
        }
    }

    #[test]
    fn code_slots_stay_outside_code_and_tabs_use_column_stops() {
        let tokens = parse(Some(&code("az --sku ⟦sku⟧ --kind ⟦kind⟧", 4, true).unwrap())).unwrap();
        assert_eq!(
            tokens.iter().map(|token| token.kind).collect::<Vec<_>>(),
            vec![MarkdownKind::Code, MarkdownKind::Reference, MarkdownKind::Code, MarkdownKind::Reference]
        );
        assert_eq!(display(&tokens), "az --sku ⟦SKU⟧ --kind ⟦KIND⟧");
        let shown = |source: &str, tab: usize| display(&parse(Some(&code(source, tab, true).unwrap())).unwrap());
        assert_eq!(shown("param(\n\t[string] $Name\n)", 4), "param(\n    [string] $Name\n)");
        assert_eq!(shown("ab\tc\td", 4), "ab  c   d");
        assert_eq!(shown("\tvalue", 0), "\tvalue");
        assert_eq!(shown("\tvalue", 16), format!("{}value", " ".repeat(16)));
    }

    #[test]
    fn escape_keep_lists_preserves_only_list_syntax_and_slots() {
        let tokens = parse(Some(&escape("- Affirmation 1 ⟦s1⟧\n- Affirmation *2* ⟦s2⟧", true, true).unwrap())).unwrap();
        assert_eq!(
            tokens.iter().map(|token| token.kind).collect::<Vec<_>>(),
            vec![
                MarkdownKind::ListMarker,
                MarkdownKind::Text,
                MarkdownKind::Reference,
                MarkdownKind::Text,
                MarkdownKind::ListMarker,
                MarkdownKind::Text,
                MarkdownKind::Reference
            ]
        );
        assert!(tokens.iter().all(|token| !token.bold && !token.italic));
        assert_eq!(display(&tokens), "• Affirmation 1 ⟦S1⟧\n• Affirmation *2* ⟦S2⟧");
        assert!(
            parse(Some(&escape("2026. choix", true, true).unwrap()))
                .unwrap()
                .iter()
                .any(|token| token.kind == MarkdownKind::ListMarker)
        );
    }

    #[test]
    fn literal_braces_do_not_swallow_following_references() {
        let tokens = parse(Some(&escape("Tapez {{ puis choisissez ⟦storage⟧ }}", false, true).unwrap())).unwrap();
        assert_eq!(display(&tokens), "Tapez {{ puis choisissez ⟦STORAGE⟧ }}");
        assert_eq!(tokens.iter().filter(|token| token.kind == MarkdownKind::Reference).count(), 1);
        assert_eq!(escape("x {⟦a⟧", false, true).unwrap_err().code(), "TEXT_SLOT_BRACE_CONFLICT");
        assert_eq!(display(&parse(Some(&code("x {⟦a⟧", 4, true).unwrap())).unwrap()), "x {⟦A⟧");
        assert_eq!(display(&parse(Some(&code("⟦id⟧", 4, false).unwrap())).unwrap()), "⟦id⟧");
    }

    #[test]
    fn malformed_slot_markers_are_errors_unless_disabled() {
        for source in ["⟦", "⟦⟧", "⟦a b⟧", "⟦_id⟧", "⟦é⟧"] {
            assert_eq!(escape(source, false, true).unwrap_err().code(), "MARKDOWN_REFERENCE_MALFORMED");
            assert_literal(source);
        }
    }

    #[test]
    fn escape_preserves_all_punctuation_and_line_breaks() {
        let text = "**bold** *italic* {{id}} {{broken }} `code` `` ` ``\n- item\n1. item\nC:\\folder\\*file* \\{{id}} [link](https://example.test) <tag>";
        let tokens = parse(Some(&escape(text, false, false).unwrap())).unwrap();
        assert_eq!(tokens.iter().map(|token| token.value.as_str()).collect::<String>(), text);
        assert!(tokens.iter().all(|token| token.kind == MarkdownKind::Text && !token.bold && !token.italic));
    }
}
