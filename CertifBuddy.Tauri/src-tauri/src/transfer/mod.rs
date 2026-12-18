//! Port of the v1 deck transfer slice: deck v2 model validation, YAML source, `.bdeck`
//! archives, import records, the import template and the bundled library.

pub mod bdeck;
pub mod deck_text;
pub mod diagnostics;
pub mod file_reader;
pub mod import_review;
pub mod imported_package;
pub mod json;
pub mod library;
pub mod markdown;
pub mod parser;
pub mod template;
pub mod validator;
pub mod yaml_writer;

use crate::core::deck::DeckCard;

pub const MAXIMUM_SOURCE_SIZE_BYTES: usize = 50 * 1024 * 1024;
pub const MAXIMUM_COMPILED_SIZE_BYTES: usize = 50 * 1024 * 1024;
pub const MAXIMUM_CARDS: usize = 5000;
pub const MAXIMUM_ELEMENTS_PER_CARD: usize = 100;
pub const MAXIMUM_OPTIONS_PER_CONTROL: usize = 100;
pub const MAXIMUM_FIELD_CHARACTERS: usize = 100_000;
pub const MAXIMUM_IMAGE_BYTES: usize = 4 * 1024 * 1024;
pub const MAXIMUM_TOTAL_IMAGE_BYTES: u64 = 50 * 1024 * 1024;

/// Port of `DeckV2`.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DeckV2 {
    pub uid: String,
    pub title: String,
    pub language: Option<String>,
    pub cards: Vec<DeckCard>,
}

/// `Guid.NewGuid().ToString("D")`.
pub(crate) fn new_guid() -> String {
    uuid::Uuid::new_v4().to_string()
}

#[cfg(test)]
pub(crate) mod tests {
    use crate::core::deck::DeckCard;

    /// `CardImageTestData.Png` (a 1×1 PNG) with its IDAT CRC corrected: v1's WPF decoder ignores
    /// the wrong CRC of the original fixture, the Rust decoder does not.
    pub(crate) const PNG: &[u8] = &[
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52, 0x00,
        0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x04, 0x00, 0x00, 0x00, 0xB5, 0x1C, 0x0C, 0x02, 0x00,
        0x00, 0x00, 0x0B, 0x49, 0x44, 0x41, 0x54, 0x78, 0xDA, 0x63, 0xFC, 0xFF, 0x1F, 0x00, 0x03, 0x03, 0x02,
        0x00, 0xEF, 0xA2, 0xA7, 0x5B, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
    ];

    pub(crate) fn card(uid: &str, question: &str, answer: &str) -> DeckCard {
        DeckCard {
            uid: uid.into(),
            instructions: None,
            question: Some(question.into()),
            answer: Some(answer.into()),
            elements: Vec::new(),
            tags: Vec::new(),
        }
    }

    pub(crate) fn temporary_directory(prefix: &str) -> std::path::PathBuf {
        let directory = std::env::temp_dir().join(format!("certifbuddy-{prefix}-{}", uuid::Uuid::new_v4()));
        std::fs::create_dir_all(&directory).unwrap();
        directory
    }

    #[test]
    fn png_fixture_is_a_valid_card_image() {
        assert!(crate::core::cards::image_validation_error(PNG).is_none());
    }
}
