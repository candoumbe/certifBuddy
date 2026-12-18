use base64::{Engine, engine::general_purpose::STANDARD};
use serde::{Deserialize, Deserializer, Serialize, Serializer};

pub const SECTION_QUESTION: u8 = 0;
pub const SECTION_ANSWER: u8 = 1;
pub const KIND_IMAGE: u8 = 0;
pub const KIND_CHECKBOX: u8 = 1;
pub const KIND_RADIO: u8 = 2;
pub const KIND_SELECT: u8 = 3;
pub const LAYOUT_STACKED: u8 = 0;
pub const LAYOUT_INLINE: u8 = 1;

mod base64_bytes {
    use super::*;

    pub fn serialize<S: Serializer>(value: &[u8], serializer: S) -> Result<S::Ok, S::Error> {
        serializer.serialize_str(&STANDARD.encode(value))
    }

    pub fn deserialize<'de, D: Deserializer<'de>>(deserializer: D) -> Result<Vec<u8>, D::Error> {
        let text = String::deserialize(deserializer)?;
        STANDARD.decode(text).map_err(serde::de::Error::custom)
    }
}

fn is_stacked(value: &u8) -> bool {
    *value == LAYOUT_STACKED
}

/// Same JSON shape as v1 `System.Text.Json` serialization of `DeckCardV2`.
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
pub struct DeckCard {
    pub uid: String,
    pub instructions: Option<String>,
    pub question: Option<String>,
    pub answer: Option<String>,
    pub elements: Vec<DeckElement>,
    #[serde(default)]
    pub tags: Vec<String>,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "$kind")]
pub enum DeckElement {
    #[serde(rename = "image")]
    Image(DeckImage),
    #[serde(rename = "checkbox")]
    Checkbox(DeckCheckbox),
    #[serde(rename = "choice")]
    Choice(DeckChoice),
}

impl DeckElement {
    pub fn id(&self) -> &str {
        match self {
            Self::Image(image) => &image.id,
            Self::Checkbox(checkbox) => &checkbox.id,
            Self::Choice(choice) => &choice.id,
        }
    }

    pub fn section(&self) -> u8 {
        match self {
            Self::Image(image) => image.section,
            Self::Checkbox(checkbox) => checkbox.section,
            Self::Choice(choice) => choice.section,
        }
    }
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
pub struct DeckImage {
    pub id: String,
    pub kind: u8,
    pub section: u8,
    pub asset_name: String,
    pub alt: Option<String>,
    #[serde(with = "base64_bytes")]
    pub image_data: Vec<u8>,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
pub struct DeckCheckbox {
    pub id: String,
    pub kind: u8,
    pub section: u8,
    pub label: String,
    pub expected: Option<bool>,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
pub struct DeckOption {
    pub id: String,
    pub label: String,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
pub struct DeckChoice {
    pub id: String,
    pub kind: u8,
    pub section: u8,
    pub label: Option<String>,
    pub options: Vec<DeckOption>,
    pub expected: Option<String>,
    #[serde(default, skip_serializing_if = "is_stacked")]
    pub layout: u8,
}

/// Deserializes stored deck content and normalizes the uid like v1.
pub fn parse_deck_card(json: &str) -> Result<DeckCard, String> {
    let mut card: DeckCard = serde_json::from_str(json).map_err(|error| error.to_string())?;
    if !crate::core::identifiers::is_valid_identifier(&card.uid) {
        return Err("identifiant de carte invalide".into());
    }
    card.uid = card.uid.to_ascii_uppercase();
    Ok(card)
}

pub fn serialize_deck_card(card: &DeckCard) -> String {
    let mut card = card.clone();
    card.uid = card.uid.to_ascii_uppercase();
    serde_json::to_string(&card).expect("deck card serializes")
}

#[cfg(test)]
mod tests {
    use super::*;

    const V1_JSON: &str = r#"{"Uid":"q1","Instructions":null,"Question":"Pick {{CHOICE}} {{CHECK}}","Answer":null,"Elements":[{"$kind":"choice","Id":"CHOICE","Kind":2,"Section":0,"Label":"Choix","Options":[{"Id":"A","Label":"Alpha"},{"Id":"B","Label":"Bravo"}],"Expected":"B","Layout":1},{"$kind":"checkbox","Id":"CHECK","Kind":1,"Section":0,"Label":"Ok","Expected":true},{"$kind":"image","Id":"IMG","Kind":0,"Section":1,"AssetName":"a.png","Alt":null,"ImageData":"iVBORw0KGgo="}],"Tags":["t"]}"#;

    #[test]
    fn reads_and_writes_the_v1_json_shape() {
        let card = parse_deck_card(V1_JSON).unwrap();
        assert_eq!(card.uid, "Q1");
        match &card.elements[2] {
            DeckElement::Image(image) => assert_eq!(&image.image_data[..4], b"\x89PNG"),
            other => panic!("{other:?}"),
        }
        let json = serialize_deck_card(&card);
        assert!(json.contains(r#""$kind":"choice""#));
        assert!(json.contains(r#""Layout":1"#));
        assert_eq!(parse_deck_card(&json).unwrap(), card);
    }

    #[test]
    fn stacked_layout_is_omitted_like_v1() {
        let mut card = parse_deck_card(V1_JSON).unwrap();
        if let DeckElement::Choice(choice) = &mut card.elements[0] {
            choice.layout = LAYOUT_STACKED;
        }
        assert!(!serialize_deck_card(&card).contains("Layout"));
    }

    #[test]
    fn rejects_unknown_element_kinds_and_invalid_uid() {
        assert!(
            parse_deck_card(&V1_JSON.replace(r#""$kind":"checkbox""#, r#""$kind":"future""#))
                .is_err()
        );
        assert!(parse_deck_card(&V1_JSON.replace(r#""Uid":"q1""#, r#""Uid":"-q""#)).is_err());
    }
}
