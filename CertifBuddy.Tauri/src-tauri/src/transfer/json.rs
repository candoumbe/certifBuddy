//! JSON helpers reproducing the v1 `System.Text.Json` behaviors that matter for compatibility.

use std::fmt;

use serde::de::{self, Deserialize, Deserializer, MapAccess, SeqAccess, Visitor};

/// Writes a JSON string like `System.Text.Json` with its default `JavaScriptEncoder`:
/// only printable ASCII outside of `"&'+<>\`` and backtick is written as is.
pub fn string(value: &str) -> String {
    let mut output = String::with_capacity(value.len() + 2);
    output.push('"');
    for unit in value.encode_utf16() {
        match unit {
            0x5C => output.push_str("\\\\"),
            0x0A => output.push_str("\\n"),
            0x0D => output.push_str("\\r"),
            0x09 => output.push_str("\\t"),
            0x08 => output.push_str("\\b"),
            0x0C => output.push_str("\\f"),
            0x22 | 0x26 | 0x27 | 0x2B | 0x3C | 0x3E | 0x60 => output.push_str(&format!("\\u{unit:04X}")),
            0x20..=0x7E => output.push(char::from(unit as u8)),
            _ => output.push_str(&format!("\\u{unit:04X}")),
        }
    }
    output.push('"');
    output
}

pub fn optional_string(value: Option<&str>) -> String {
    value.map_or_else(|| "null".to_owned(), string)
}

/// A parsed JSON value that keeps duplicate object properties, so they can be reported.
#[derive(Debug, Clone, PartialEq)]
pub enum JsonNode {
    Null,
    Bool(bool),
    Number(serde_json::Number),
    String(String),
    Array(Vec<JsonNode>),
    Object(Vec<(String, JsonNode)>),
}

impl JsonNode {
    pub fn depth(&self) -> usize {
        match self {
            Self::Array(items) => 1 + items.iter().map(Self::depth).max().unwrap_or(0),
            Self::Object(entries) => 1 + entries.iter().map(|(_, value)| value.depth()).max().unwrap_or(0),
            _ => 0,
        }
    }

    /// Returns the first `path.name` declared twice, like v1 `ValidateNoDuplicateProperties`.
    pub fn first_duplicate(&self, path: &str) -> Option<String> {
        match self {
            Self::Object(entries) => {
                let mut names = std::collections::HashSet::new();
                for (name, value) in entries {
                    if !names.insert(name.as_str()) {
                        return Some(format!("{path}.{name}"));
                    }
                    if let Some(duplicate) = value.first_duplicate(&format!("{path}.{name}")) {
                        return Some(duplicate);
                    }
                }
                None
            }
            Self::Array(items) => items
                .iter()
                .enumerate()
                .find_map(|(index, item)| item.first_duplicate(&format!("{path}[{index}]"))),
            _ => None,
        }
    }

    pub fn into_value(self) -> serde_json::Value {
        match self {
            Self::Null => serde_json::Value::Null,
            Self::Bool(value) => serde_json::Value::Bool(value),
            Self::Number(value) => serde_json::Value::Number(value),
            Self::String(value) => serde_json::Value::String(value),
            Self::Array(items) => serde_json::Value::Array(items.into_iter().map(Self::into_value).collect()),
            Self::Object(entries) => {
                serde_json::Value::Object(entries.into_iter().map(|(name, value)| (name, value.into_value())).collect())
            }
        }
    }
}

struct NodeVisitor;

impl<'de> Visitor<'de> for NodeVisitor {
    type Value = JsonNode;

    fn expecting(&self, formatter: &mut fmt::Formatter) -> fmt::Result {
        formatter.write_str("a JSON value")
    }

    fn visit_bool<E>(self, value: bool) -> Result<JsonNode, E> {
        Ok(JsonNode::Bool(value))
    }

    fn visit_i64<E>(self, value: i64) -> Result<JsonNode, E> {
        Ok(JsonNode::Number(value.into()))
    }

    fn visit_u64<E>(self, value: u64) -> Result<JsonNode, E> {
        Ok(JsonNode::Number(value.into()))
    }

    fn visit_f64<E: de::Error>(self, value: f64) -> Result<JsonNode, E> {
        serde_json::Number::from_f64(value)
            .map(JsonNode::Number)
            .ok_or_else(|| E::custom("invalid number"))
    }

    fn visit_str<E>(self, value: &str) -> Result<JsonNode, E> {
        Ok(JsonNode::String(value.to_owned()))
    }

    fn visit_string<E>(self, value: String) -> Result<JsonNode, E> {
        Ok(JsonNode::String(value))
    }

    fn visit_unit<E>(self) -> Result<JsonNode, E> {
        Ok(JsonNode::Null)
    }

    fn visit_none<E>(self) -> Result<JsonNode, E> {
        Ok(JsonNode::Null)
    }

    fn visit_seq<A: SeqAccess<'de>>(self, mut sequence: A) -> Result<JsonNode, A::Error> {
        let mut items = Vec::new();
        while let Some(item) = sequence.next_element()? {
            items.push(item);
        }
        Ok(JsonNode::Array(items))
    }

    fn visit_map<A: MapAccess<'de>>(self, mut map: A) -> Result<JsonNode, A::Error> {
        let mut entries = Vec::new();
        while let Some((name, value)) = map.next_entry::<String, JsonNode>()? {
            entries.push((name, value));
        }
        Ok(JsonNode::Object(entries))
    }
}

impl<'de> Deserialize<'de> for JsonNode {
    fn deserialize<D: Deserializer<'de>>(deserializer: D) -> Result<Self, D::Error> {
        deserializer.deserialize_any(NodeVisitor)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn strings_are_escaped_like_the_default_system_text_json_encoder() {
        assert_eq!(string("a\"b"), r#""a\u0022b""#);
        assert_eq!(string("é <&>'+` \\ \n"), r#""\u00E9 \u003C\u0026\u003E\u0027\u002B\u0060 \\ \n""#);
        assert_eq!(string("😀"), r#""\uD83D\uDE00""#);
        assert_eq!(string("\u{1}"), r#""\u0001""#);
        let round_trip: String = serde_json::from_str(&string("Résolution « x » 😀 \"q\"")).unwrap();
        assert_eq!(round_trip, "Résolution « x » 😀 \"q\"");
    }

    #[test]
    fn nodes_keep_and_report_duplicate_properties() {
        let node: JsonNode = serde_json::from_str(r#"{"a":[{"b":1,"b":2}],"c":{}}"#).unwrap();
        assert_eq!(node.first_duplicate("$").as_deref(), Some("$.a[0].b"));
        assert_eq!(node.depth(), 3);
    }
}
