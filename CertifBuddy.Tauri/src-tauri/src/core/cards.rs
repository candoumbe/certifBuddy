use std::collections::HashSet;

use serde::{Deserialize, Serialize};

use super::deck::DeckCard;
use super::identifiers::is_valid_language_tag;
use super::text::{format, text};

pub const MINIMUM_CHOICES: usize = 2;
pub const MAXIMUM_CHOICES: usize = 10;
pub const MAXIMUM_CHOICE_LENGTH: usize = 500;
pub const MAXIMUM_TAGS_PER_CARD: usize = 20;
const MAXIMUM_TAG_LENGTH: usize = 64;
const MAXIMUM_LANGUAGE_LENGTH: usize = 255;
pub const MAXIMUM_IMAGE_SIZE_BYTES: usize = 4 * 1024 * 1024;
pub const MAXIMUM_IMAGE_PIXEL_COUNT: u64 = 16_000_000;

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize, Default)]
#[serde(rename_all = "camelCase")]
pub enum CardType {
    #[default]
    Card,
    Qcm,
}

impl CardType {
    pub fn to_database(self) -> &'static str {
        match self {
            Self::Card => "card",
            Self::Qcm => "qcm",
        }
    }

    pub fn from_database(value: &str) -> Self {
        if value == "qcm" {
            Self::Qcm
        } else {
            Self::Card
        }
    }
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct CardChoice {
    pub text: String,
    pub is_correct: bool,
}

#[derive(Debug, Clone, PartialEq, Eq, Default)]
pub struct CardContent {
    pub question: String,
    pub answer: String,
    pub explanation: Option<String>,
    pub language: Option<String>,
    pub tags: Vec<String>,
    pub card_type: CardType,
    pub choices: Vec<CardChoice>,
    pub image_data: Option<Vec<u8>>,
    pub answer_image_data: Option<Vec<u8>>,
    pub deck_content: Option<DeckCard>,
}

/// Port of `CardChoices.DeriveAnswer`.
pub fn derive_answer(choices: &[CardChoice]) -> String {
    choices
        .iter()
        .filter(|choice| choice.is_correct)
        .map(|choice| choice.text.as_str())
        .collect::<Vec<_>>()
        .join("\n")
}

/// Port of `CardChoices.GetValidationError`; messages are the French v1 diagnostics.
pub fn choices_validation_error(card_type: CardType, choices: &[CardChoice]) -> Option<String> {
    if card_type == CardType::Card {
        return (!choices.is_empty()).then(|| text("ParserChoicesOnlyForQcm", "fr"));
    }
    if !(MINIMUM_CHOICES..=MAXIMUM_CHOICES).contains(&choices.len()) {
        return Some(format(
            "ParserChoiceCount",
            "fr",
            &[&MINIMUM_CHOICES, &MAXIMUM_CHOICES],
        ));
    }
    let mut unique = HashSet::new();
    for choice in choices {
        let value = choice.text.trim();
        if !(1..=MAXIMUM_CHOICE_LENGTH).contains(&value.chars().count()) {
            return Some(format(
                "ParserChoiceLength",
                "fr",
                &[&MAXIMUM_CHOICE_LENGTH],
            ));
        }
        if !unique.insert(value.to_lowercase()) {
            return Some(text("ParserChoiceDuplicate", "fr"));
        }
    }
    (!choices.iter().any(|choice| choice.is_correct)).then(|| text("ParserChoiceNoCorrect", "fr"))
}

/// Port of `CardChoices.ParseEditorText`: one choice per line, `[x]` marks a correct one.
pub fn parse_editor_choices(value: &str) -> Vec<CardChoice> {
    value
        .split(['\r', '\n'])
        .map(str::trim)
        .filter(|line| !line.is_empty())
        .map(|line| {
            if line.len() >= 3 && line[..3].eq_ignore_ascii_case("[x]") {
                CardChoice {
                    text: line[3..].trim().to_owned(),
                    is_correct: true,
                }
            } else if line.starts_with("[ ]") || line.starts_with("[]") {
                let close = line.find(']').map_or(0, |index| index + 1);
                CardChoice {
                    text: line[close..].trim().to_owned(),
                    is_correct: false,
                }
            } else {
                CardChoice {
                    text: line.to_owned(),
                    is_correct: false,
                }
            }
        })
        .collect()
}

/// Port of `CardChoices.FormatEditorText`.
pub fn format_editor_choices(choices: &[CardChoice]) -> String {
    choices
        .iter()
        .map(|choice| {
            format!(
                "{} {}",
                if choice.is_correct { "[x]" } else { "[ ]" },
                choice.text
            )
        })
        .collect::<Vec<_>>()
        .join("\n")
}

/// Port of `CardImageValidator.GetValidationDiagnostic`; returns `(code, French message)`.
pub fn image_validation_error(data: &[u8]) -> Option<(&'static str, String)> {
    if data.is_empty() || data.len() > MAXIMUM_IMAGE_SIZE_BYTES {
        return Some(("IMAGE_SIZE_INVALID", text("ParserImageSize", "fr")));
    }
    let format = if data.starts_with(b"\x89PNG\r\n\x1a\n") {
        image::ImageFormat::Png
    } else if data.len() >= 3 && data[..3] == [0xFF, 0xD8, 0xFF] {
        image::ImageFormat::Jpeg
    } else {
        return Some(("IMAGE_FORMAT_UNSUPPORTED", text("ParserImageFormat", "fr")));
    };
    let invalid = || Some(("IMAGE_INVALID", text("ParserImageFormat", "fr")));
    if format == image::ImageFormat::Png {
        // WPF's PNG decoder does not verify chunk CRCs: v1 accepts such images, so v2 must too.
        let mut decoder = png::Decoder::new(std::io::Cursor::new(data));
        decoder.ignore_checksums(true);
        decoder.set_limits(png::Limits { bytes: usize::MAX });
        let Ok(mut reader) = decoder.read_info() else {
            return invalid();
        };
        let (width, height) = (reader.info().width, reader.info().height);
        if u64::from(width) * u64::from(height) > MAXIMUM_IMAGE_PIXEL_COUNT {
            return Some(("IMAGE_SIZE_INVALID", text("ParserImagePixelCount", "fr")));
        }
        let Some(size) = reader.output_buffer_size() else {
            return invalid();
        };
        let mut buffer = vec![0; size];
        if reader.next_frame(&mut buffer).is_err() {
            return invalid();
        }
        return None;
    }
    let reader = image::ImageReader::with_format(std::io::Cursor::new(data), format);
    let Ok((width, height)) = reader.into_dimensions() else {
        return invalid();
    };
    if u64::from(width) * u64::from(height) > MAXIMUM_IMAGE_PIXEL_COUNT {
        return Some(("IMAGE_SIZE_INVALID", text("ParserImagePixelCount", "fr")));
    }
    let mut decoder = image::ImageReader::with_format(std::io::Cursor::new(data), format);
    decoder.no_limits();
    if decoder.decode().is_err() {
        return invalid();
    }
    None
}

/// Port of `CardContentValidator.ValidateAndNormalize`.
pub fn validate_and_normalize(content: CardContent) -> Result<CardContent, String> {
    if content.question.trim().is_empty() && content.image_data.is_none() {
        return Err("A question is required.".into());
    }
    if content
        .image_data
        .as_deref()
        .is_some_and(|data| image_validation_error(data).is_some())
    {
        return Err("The question image is invalid.".into());
    }
    if content
        .answer_image_data
        .as_deref()
        .is_some_and(|data| image_validation_error(data).is_some())
    {
        return Err("The answer image is invalid.".into());
    }
    if let Some(error) = choices_validation_error(content.card_type, &content.choices) {
        return Err(error);
    }
    let choices: Vec<_> = content
        .choices
        .iter()
        .map(|choice| CardChoice {
            text: choice.text.trim().to_owned(),
            is_correct: choice.is_correct,
        })
        .collect();
    let answer = if content.card_type == CardType::Qcm && content.answer.trim().is_empty() {
        derive_answer(&choices)
    } else {
        content.answer.clone()
    };
    if answer.trim().is_empty() {
        return Err("An answer is required.".into());
    }
    let language = content.language.filter(|value| !value.trim().is_empty());
    if let Some(value) = &language {
        if !(2..=MAXIMUM_LANGUAGE_LENGTH).contains(&value.chars().count())
            || !is_valid_language_tag(value)
        {
            return Err("The language tag is invalid.".into());
        }
    }
    if content.tags.len() > MAXIMUM_TAGS_PER_CARD {
        return Err(format!(
            "A card can have at most {MAXIMUM_TAGS_PER_CARD} tags."
        ));
    }
    let mut unique = HashSet::new();
    let mut tags = Vec::with_capacity(content.tags.len());
    for value in &content.tags {
        let tag = value.trim();
        if !(1..=MAXIMUM_TAG_LENGTH).contains(&tag.chars().count()) {
            return Err(format!(
                "A tag must contain between 1 and {MAXIMUM_TAG_LENGTH} characters."
            ));
        }
        if unique.insert(tag.to_lowercase()) {
            tags.push(tag.to_owned());
        }
    }
    Ok(CardContent {
        answer,
        explanation: content.explanation.filter(|value| !value.trim().is_empty()),
        language,
        tags,
        choices,
        ..content
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn png(width: u32, height: u32) -> Vec<u8> {
        let mut bytes = Vec::new();
        image::RgbaImage::new(width, height)
            .write_to(
                &mut std::io::Cursor::new(&mut bytes),
                image::ImageFormat::Png,
            )
            .unwrap();
        bytes
    }

    fn choice(text: &str, is_correct: bool) -> CardChoice {
        CardChoice {
            text: text.into(),
            is_correct,
        }
    }

    #[test]
    fn qcm_choices_follow_v1_rules() {
        assert!(choices_validation_error(CardType::Card, &[]).is_none());
        assert!(choices_validation_error(CardType::Card, &[choice("a", true)]).is_some());
        assert!(choices_validation_error(CardType::Qcm, &[choice("a", true)]).is_some());
        assert!(
            choices_validation_error(CardType::Qcm, &[choice("A", true), choice(" a ", false)])
                .is_some()
        );
        assert!(
            choices_validation_error(CardType::Qcm, &[choice("a", false), choice("b", false)])
                .is_some()
        );
        assert!(
            choices_validation_error(CardType::Qcm, &[choice("a", true), choice("b", false)])
                .is_none()
        );
    }

    #[test]
    fn editor_choices_round_trip() {
        let parsed = parse_editor_choices("[x] Bonne\r\n[ ] Mauvaise\n\n[] Autre\nLibre");
        assert_eq!(
            parsed,
            vec![
                choice("Bonne", true),
                choice("Mauvaise", false),
                choice("Autre", false),
                choice("Libre", false)
            ]
        );
        assert_eq!(
            format_editor_choices(&parsed[..2]),
            "[x] Bonne\n[ ] Mauvaise"
        );
    }

    #[test]
    fn normalization_derives_qcm_answer_and_deduplicates_tags() {
        let content = validate_and_normalize(CardContent {
            question: "Q".into(),
            card_type: CardType::Qcm,
            choices: vec![choice(" A ", true), choice("B", false), choice("C", true)],
            tags: vec![" az ".into(), "AZ".into(), "b".into()],
            explanation: Some("  ".into()),
            language: Some("fr-FR".into()),
            ..Default::default()
        })
        .unwrap();
        assert_eq!(content.answer, "A\nC");
        assert_eq!(content.tags, vec!["az", "b"]);
        assert_eq!(content.explanation, None);
        assert!(
            validate_and_normalize(CardContent {
                question: "Q".into(),
                answer: "A".into(),
                language: Some("fr_FR".into()),
                ..Default::default()
            })
            .is_err()
        );
        assert!(
            validate_and_normalize(CardContent {
                question: " ".into(),
                answer: "A".into(),
                ..Default::default()
            })
            .is_err()
        );
    }

    #[test]
    fn images_must_be_decodable_png_or_jpeg_within_limits() {
        assert!(image_validation_error(&png(2, 2)).is_none());
        assert_eq!(
            image_validation_error(b"GIF89a").unwrap().0,
            "IMAGE_FORMAT_UNSUPPORTED"
        );
        assert_eq!(
            image_validation_error(b"\x89PNG\r\n\x1a\nbroken")
                .unwrap()
                .0,
            "IMAGE_INVALID"
        );
        assert_eq!(image_validation_error(&[]).unwrap().0, "IMAGE_SIZE_INVALID");
    }

    #[test]
    fn png_with_bad_chunk_crc_is_accepted_like_wpf() {
        let mut bytes = png(2, 2);
        // IHDR CRC: signature (8) + length (4) + type (4) + data (13).
        bytes[29] ^= 0xFF;
        assert!(image_validation_error(&bytes).is_none());
    }
}
