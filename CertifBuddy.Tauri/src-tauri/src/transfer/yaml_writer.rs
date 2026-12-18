//! Port of `DeckYamlSerializer`: decompiles a deck to the YAML v2 source format.
//!
//! The output is semantically identical to v1 (same keys, order and omitted nulls); strings
//! that cannot stay plain are double-quoted, which YamlDotNet may format differently.

use yaml_rust2::scanner::TScalarStyle;

use super::diagnostics::{DeckError, DeckResult};
use super::parser::is_non_string_scalar;
use super::validator::validate;
use super::{DeckV2, MAXIMUM_SOURCE_SIZE_BYTES};
use crate::core::deck::{DeckElement, KIND_RADIO, LAYOUT_INLINE, SECTION_QUESTION};

enum Value {
    Integer(i64),
    Bool(bool),
    Text(String),
    Sequence(Vec<Value>),
    Map(Vec<(&'static str, Value)>),
}

fn map(fields: Vec<(&'static str, Option<Value>)>) -> Value {
    Value::Map(fields.into_iter().filter_map(|(key, value)| value.map(|value| (key, value))).collect())
}

fn text(value: &str) -> Option<Value> {
    Some(Value::Text(value.to_owned()))
}

fn optional_text(value: Option<&str>) -> Option<Value> {
    value.map(|value| Value::Text(value.to_owned()))
}

fn element(element: &DeckElement) -> Value {
    match element {
        DeckElement::Image(image) => map(vec![
            ("id", text(&image.id)),
            ("kind", text("image")),
            ("section", text(if image.section == SECTION_QUESTION { "question" } else { "answer" })),
            ("asset", text(&image.asset_name)),
            ("alt", optional_text(image.alt.as_deref())),
        ]),
        DeckElement::Checkbox(checkbox) => map(vec![
            ("id", text(&checkbox.id)),
            ("kind", text("checkbox")),
            ("section", text("question")),
            ("label", text(&checkbox.label)),
            ("expected", checkbox.expected.map(Value::Bool)),
        ]),
        DeckElement::Choice(control) => map(vec![
            ("id", text(&control.id)),
            ("kind", text(if control.kind == KIND_RADIO { "radio" } else { "select" })),
            ("section", text("question")),
            ("label", optional_text(control.label.as_deref())),
            (
                "layout",
                (control.kind == KIND_RADIO)
                    .then(|| Value::Text(if control.layout == LAYOUT_INLINE { "inline" } else { "stacked" }.into())),
            ),
            ("expected", optional_text(control.expected.as_deref())),
            (
                "options",
                Some(Value::Sequence(
                    control
                        .options
                        .iter()
                        .map(|option| map(vec![("id", text(&option.id)), ("label", text(&option.label))]))
                        .collect(),
                )),
            ),
        ]),
    }
}

/// Port of `DeckYamlSerializer.Write`.
pub fn write(deck: &DeckV2) -> DeckResult<Vec<u8>> {
    validate(deck, false)?;
    let source = map(vec![
        ("schemaVersion", Some(Value::Integer(2))),
        ("uid", text(&deck.uid.to_ascii_uppercase())),
        ("title", text(&deck.title)),
        ("language", optional_text(deck.language.as_deref())),
        (
            "cards",
            Some(Value::Sequence(
                deck.cards
                    .iter()
                    .map(|card| {
                        map(vec![
                            ("uid", text(&card.uid.to_ascii_uppercase())),
                            ("instructions", optional_text(card.instructions.as_deref())),
                            ("question", optional_text(card.question.as_deref())),
                            ("answer", optional_text(card.answer.as_deref())),
                            ("elements", Some(Value::Sequence(card.elements.iter().map(element).collect()))),
                            ("tags", Some(Value::Sequence(card.tags.iter().map(|tag| Value::Text(tag.clone())).collect()))),
                        ])
                    })
                    .collect(),
            )),
        ),
    ]);
    let mut yaml = String::new();
    emit_map_entries(&source, 0, &mut yaml);
    if yaml.len() > MAXIMUM_SOURCE_SIZE_BYTES {
        return Err(DeckError::invalid("YAML_TOO_LARGE", "Le YAML produit dépasse 50 Mio.", None));
    }
    Ok(yaml.into_bytes())
}

fn scalar(value: &Value) -> Option<String> {
    match value {
        Value::Integer(value) => Some(value.to_string()),
        Value::Bool(value) => Some(value.to_string()),
        Value::Text(value) => Some(quote_if_necessary(value)),
        Value::Sequence(items) if items.is_empty() => Some("[]".into()),
        Value::Map(entries) if entries.is_empty() => Some("{}".into()),
        _ => None,
    }
}

fn emit_map_entries(value: &Value, indent: usize, output: &mut String) {
    let Value::Map(entries) = value else { return };
    for (index, (key, value)) in entries.iter().enumerate() {
        if index > 0 {
            output.push_str(&" ".repeat(indent));
        }
        emit_entry(key, value, indent, output);
    }
}

fn emit_entry(key: &str, value: &Value, indent: usize, output: &mut String) {
    output.push_str(key);
    output.push(':');
    if let Some(scalar) = scalar(value) {
        output.push(' ');
        output.push_str(&scalar);
        output.push('\n');
        return;
    }
    output.push('\n');
    match value {
        Value::Sequence(items) => {
            for item in items {
                output.push_str(&" ".repeat(indent));
                output.push_str("- ");
                match scalar(item) {
                    Some(scalar) => {
                        output.push_str(&scalar);
                        output.push('\n');
                    }
                    None => emit_map_entries(item, indent + 2, output),
                }
            }
        }
        Value::Map(_) => {
            output.push_str(&" ".repeat(indent + 2));
            emit_map_entries(value, indent + 2, output);
        }
        _ => {}
    }
}

fn is_plain_safe(value: &str) -> bool {
    let Some(first) = value.chars().next() else {
        return false;
    };
    let last = value.chars().last().unwrap_or(first);
    let lower = value.to_ascii_lowercase();
    !(first.is_whitespace()
        || last.is_whitespace()
        || last == ':'
        || "-?:,[]{}#&*!|>'\"%@`".contains(first)
        || value.contains(": ")
        || value.contains(" #")
        || value.chars().any(|character| character.is_control() || matches!(character, '\u{feff}' | '\u{85}' | '\u{2028}' | '\u{2029}'))
        || matches!(lower.as_str(), "~" | "null" | "true" | "false" | "yes" | "no" | "on" | "off" | "y" | "n")
        || is_non_string_scalar(value, TScalarStyle::Plain)
        || value.starts_with("0x")
        || value.starts_with("0o")
        || value.starts_with('.'))
}

fn quote_if_necessary(value: &str) -> String {
    if is_plain_safe(value) {
        return value.to_owned();
    }
    let mut output = String::with_capacity(value.len() + 2);
    output.push('"');
    for character in value.chars() {
        match character {
            '"' => output.push_str("\\\""),
            '\\' => output.push_str("\\\\"),
            '\n' => output.push_str("\\n"),
            '\r' => output.push_str("\\r"),
            '\t' => output.push_str("\\t"),
            character if character.is_control() || matches!(character, '\u{feff}' | '\u{2028}' | '\u{2029}') => {
                output.push_str(&format!("\\u{:04X}", character as u32));
            }
            character => output.push(character),
        }
    }
    output.push('"');
    output
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::transfer::parser::tests::Fixture;
    use crate::transfer::template;

    #[test]
    fn decompiled_yaml_parses_back_to_the_same_deck() {
        let fixture = Fixture::new();
        let deck = fixture.parse(&template::create_yaml()).unwrap();
        let mut tricky = deck.clone();
        tricky.title = "true".into();
        tricky.cards[0].question = Some("Line 1\n- \"quoted\" : # \\ `x`\t\u{1}".into());
        tricky.cards[0].tags = vec!["1.5".into(), "null".into(), "a: b".into(), "-x".into()];
        tricky.cards[0].uid = "01".into();
        for source in [deck, tricky] {
            let yaml = write(&source).unwrap();
            let restored = crate::transfer::parser::parse(&yaml, &fixture.directory, true).unwrap();
            assert_eq!(restored, DeckV2 { uid: source.uid.to_uppercase(), ..source }, "{}", String::from_utf8_lossy(&yaml));
        }
    }
}
