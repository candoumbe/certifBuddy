//! Ports of `ImportedCard`, `ImportedPackage`, `PackageImportRecords` and `DeckContentFactory`.

use base64::{Engine, engine::general_purpose::STANDARD};
use chrono::{DateTime, Utc};
use serde::Serialize;

use super::bdeck::normalize_identifier;
use super::deck_text::escape;
use super::diagnostics::{DeckError, DeckResult};
use super::validator::validate;
use super::{DeckV2, new_guid};
use crate::core::cards::{CardChoice, CardType, derive_answer, image_validation_error};
use crate::core::deck::{
    DeckCard, DeckCheckbox, DeckChoice, DeckElement, DeckImage, DeckOption, KIND_CHECKBOX, KIND_IMAGE, KIND_RADIO,
    LAYOUT_STACKED, SECTION_ANSWER, SECTION_QUESTION,
};
use crate::core::text::text;
use crate::storage::cards::CardRecord;
use crate::storage::packages::PackageRecord;

#[derive(Debug, Clone, PartialEq, Eq, Default)]
pub struct ImportedCard {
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

impl ImportedCard {
    pub fn tags_display(&self) -> String {
        self.tags.join(", ")
    }

    pub fn is_qcm(&self) -> bool {
        self.card_type == CardType::Qcm
    }

    /// `CardChoices.FormatDisplay`.
    pub fn choices_display(&self) -> String {
        self.choices
            .iter()
            .map(|choice| format!("{}{}", if choice.is_correct { "✓ " } else { "○ " }, choice.text))
            .collect::<Vec<_>>()
            .join("\r\n")
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ImportedPackage {
    pub title: String,
    pub cards: Vec<ImportedCard>,
    pub uid: Option<String>,
    pub language: Option<String>,
}

/// `PackageRecord` of a package about to be created.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct NewPackage {
    pub id: String,
    pub name: String,
    pub created_at: DateTime<Utc>,
    pub updated_at: DateTime<Utc>,
    pub language: Option<String>,
}

/// `CardRecord` of a card about to be created.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct NewCard {
    pub id: String,
    pub uid: String,
    pub package_id: String,
    pub position: i64,
    pub question: String,
    pub answer: String,
    pub explanation: Option<String>,
    pub language: Option<String>,
    pub created_at: DateTime<Utc>,
    pub tags: Vec<String>,
    pub card_type: CardType,
    pub choices: Vec<CardChoice>,
    pub image_data: Option<Vec<u8>>,
    pub answer_image_data: Option<Vec<u8>>,
    pub deck_content: Option<DeckCard>,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct PackageImportRecords {
    pub package: NewPackage,
    pub cards: Vec<NewCard>,
    pub imported_at: DateTime<Utc>,
}

/// A .NET `ArgumentException` message, including its parameter suffix.
pub fn argument_message(message: &str, parameter: &str) -> String {
    format!("{message} (Parameter '{parameter}')")
}

impl ImportedPackage {
    /// `ImportedPackage.CreateRecords(packageName, cards, importedAt)`; errors are `ArgumentException` messages.
    pub fn create_records_with(
        &self,
        package_name: &str,
        cards: &[ImportedCard],
        imported_at: DateTime<Utc>,
    ) -> Result<PackageImportRecords, String> {
        if cards.is_empty() {
            return Err(argument_message("Le paquet doit contenir au moins une carte acceptée.", "cards"));
        }
        if cards.iter().any(|card| {
            card.deck_content.is_none()
                && ((card.question.trim().is_empty() && card.image_data.is_none()) || card.answer.trim().is_empty())
        }) {
            return Err(argument_message(
                "Toutes les cartes acceptées doivent avoir une question et une réponse non blanches.",
                "cards",
            ));
        }
        if cards.iter().any(|card| {
            card.deck_content.is_none()
                && card.image_data.as_deref().is_some_and(|data| image_validation_error(data).is_some())
        }) {
            return Err(argument_message("Every question image must be a valid PNG or JPEG up to 4 MiB.", "cards"));
        }
        if cards.iter().any(|card| {
            card.deck_content.is_none()
                && card.answer_image_data.as_deref().is_some_and(|data| image_validation_error(data).is_some())
        }) {
            return Err(argument_message("Every answer image must be a valid PNG or JPEG up to 4 MiB.", "cards"));
        }
        let name = package_name.trim();
        if !(1..=100).contains(&name.chars().count()) {
            return Err(argument_message(
                "Le nom du paquet doit contenir entre 1 et 100 caractères.",
                "packageName",
            ));
        }
        let package_id = match &self.uid {
            None => new_guid(),
            Some(uid) => normalize_identifier(Some(uid), "$.uid").map_err(|error| error.message)?,
        };
        let records = cards
            .iter()
            .enumerate()
            .map(|(position, card)| {
                let card_id = new_guid();
                let deck_content = card
                    .deck_content
                    .clone()
                    .map(|content| {
                        Ok::<_, DeckError>(DeckCard {
                            uid: normalize_identifier(Some(&content.uid), "$.cards.uid")?,
                            ..content
                        })
                    })
                    .transpose()
                    .map_err(|error| error.message)?;
                Ok(NewCard {
                    uid: deck_content.as_ref().map_or_else(|| card_id.clone(), |content| content.uid.clone()),
                    id: card_id,
                    package_id: package_id.clone(),
                    position: position as i64,
                    question: card.question.clone(),
                    answer: card.answer.clone(),
                    explanation: card.explanation.clone(),
                    language: card.language.clone(),
                    created_at: imported_at,
                    tags: card.tags.clone(),
                    card_type: card.card_type,
                    choices: card.choices.clone(),
                    image_data: card.image_data.clone(),
                    answer_image_data: card.answer_image_data.clone(),
                    deck_content,
                })
            })
            .collect::<Result<Vec<_>, String>>()?;
        Ok(PackageImportRecords {
            package: NewPackage {
                id: package_id,
                name: name.to_owned(),
                created_at: imported_at,
                updated_at: imported_at,
                language: self.language.clone(),
            },
            cards: records,
            imported_at,
        })
    }

    pub fn create_records(&self, package_name: &str, imported_at: DateTime<Utc>) -> Result<PackageImportRecords, String> {
        self.create_records_with(package_name, &self.cards, imported_at)
    }

    /// `ImportedPackage.FromDeckV2`.
    pub fn from_deck_v2(deck: &DeckV2) -> DeckResult<Self> {
        validate(deck, true)?;
        Ok(Self {
            title: deck.title.clone(),
            cards: deck
                .cards
                .iter()
                .map(|card| ImportedCard {
                    question: card.question.clone().unwrap_or_default(),
                    answer: card.answer.clone().unwrap_or_default(),
                    language: deck.language.clone(),
                    tags: card.tags.clone(),
                    deck_content: Some(DeckCard { uid: card.uid.to_ascii_uppercase(), ..card.clone() }),
                    ..Default::default()
                })
                .collect(),
            uid: Some(deck.uid.to_ascii_uppercase()),
            language: deck.language.clone(),
        })
    }
}

/// `DeckContentFactory.FromPlainCard`.
pub fn from_plain_card(card: &ImportedCard, uid: &str) -> DeckResult<DeckCard> {
    let mut elements = Vec::new();
    if let Some(image) = &card.image_data {
        elements.push(DeckElement::Image(DeckImage {
            id: "QUESTIONIMAGE".into(),
            kind: KIND_IMAGE,
            section: SECTION_QUESTION,
            asset_name: "question.png".into(),
            alt: None,
            image_data: image.clone(),
        }));
    }
    if let Some(image) = &card.answer_image_data {
        elements.push(DeckElement::Image(DeckImage {
            id: "ANSWERIMAGE".into(),
            kind: KIND_IMAGE,
            section: SECTION_ANSWER,
            asset_name: "answer.png".into(),
            alt: None,
            image_data: image.clone(),
        }));
    }
    if card.is_qcm() {
        if card.choices.iter().filter(|choice| choice.is_correct).count() > 1 {
            elements.extend(card.choices.iter().enumerate().map(|(index, choice)| {
                DeckElement::Checkbox(DeckCheckbox {
                    id: format!("CHOICE{}", index + 1),
                    kind: KIND_CHECKBOX,
                    section: SECTION_QUESTION,
                    label: choice.text.clone(),
                    expected: Some(choice.is_correct),
                })
            }));
        } else {
            let options: Vec<DeckOption> = card
                .choices
                .iter()
                .enumerate()
                .map(|(index, choice)| DeckOption { id: format!("OPTION{}", index + 1), label: choice.text.clone() })
                .collect();
            let correct = card.choices.iter().position(|choice| choice.is_correct);
            elements.push(DeckElement::Choice(DeckChoice {
                id: "CHOICES".into(),
                kind: KIND_RADIO,
                section: SECTION_QUESTION,
                label: None,
                expected: correct.map(|index| options[index].id.clone()),
                options,
                layout: LAYOUT_STACKED,
            }));
        }
    }
    let mut answer = if card.is_qcm() && card.answer.trim().is_empty() {
        derive_answer(&card.choices)
    } else {
        card.answer.clone()
    };
    if let Some(explanation) = card.explanation.as_deref().filter(|value| !value.trim().is_empty()) {
        answer = if answer.trim().is_empty() { explanation.to_owned() } else { format!("{answer}\n\n{explanation}") };
    }
    Ok(DeckCard {
        uid: normalize_identifier(Some(uid), "$.cards.uid")?,
        instructions: None,
        question: Some(escape(&card.question, false, false)?),
        answer: Some(escape(&answer, false, false)?),
        elements,
        tags: card.tags.clone(),
    })
}

fn decode(value: Option<&str>) -> Option<Vec<u8>> {
    value.and_then(|data| STANDARD.decode(data).ok())
}

/// The plain content of a stored card, as v1 rebuilds an `ImportedCard` from a `CardRecord`.
pub fn imported_card_of(card: &CardRecord) -> ImportedCard {
    ImportedCard {
        question: card.question.clone(),
        answer: card.answer.clone(),
        explanation: card.explanation.clone(),
        language: card.language.clone(),
        tags: card.tags.clone(),
        card_type: card.card_type,
        choices: card.choices.clone(),
        image_data: decode(card.image_data.as_deref()),
        answer_image_data: decode(card.answer_image_data.as_deref()),
        deck_content: None,
    }
}

/// Errors of `DeckContentFactory.FromRecords`: an `ArgumentException` or `InvalidDataException`.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
pub enum ExportError {
    Argument(String),
    InvalidData(String),
}

impl ExportError {
    pub fn message(&self) -> &str {
        match self {
            Self::Argument(message) | Self::InvalidData(message) => message,
        }
    }
}

/// `DeckContentFactory.FromRecords`.
pub fn from_records(package: &PackageRecord, cards: &[CardRecord]) -> Result<DeckV2, ExportError> {
    if cards.iter().any(|card| !card.package_id.eq_ignore_ascii_case(&package.id)) {
        return Err(ExportError::Argument(argument_message(
            "All cards must belong to the exported package.",
            "cards",
        )));
    }
    let mut languages: Vec<Option<String>> = Vec::new();
    for card in cards {
        let lower = card.language.as_ref().map(|language| language.to_lowercase());
        if !languages.iter().any(|known| known.as_ref().map(|language| language.to_lowercase()) == lower) {
            languages.push(card.language.clone());
        }
    }
    if package.language.is_none() && languages.len() > 1 {
        return Err(ExportError::InvalidData(text("DeckMixedLanguages", "fr")));
    }
    let invalid = |error: DeckError| ExportError::InvalidData(error.message);
    let mut ordered: Vec<&CardRecord> = cards.iter().collect();
    ordered.sort_by_key(|card| card.position);
    let deck_cards = ordered
        .into_iter()
        .map(|card| match &card.deck_content {
            Some(content) => Ok(DeckCard { uid: normalize_identifier(Some(&content.uid), "$.cards.uid")?, ..content.clone() }),
            None => from_plain_card(&imported_card_of(card), &card.uid),
        })
        .collect::<DeckResult<Vec<_>>>()
        .map_err(invalid)?;
    let deck = DeckV2 {
        uid: normalize_identifier(Some(&package.id), "$.uid").map_err(invalid)?,
        title: package.name.clone(),
        language: package.language.clone().or_else(|| match languages.as_slice() {
            [single] => single.clone(),
            _ => None,
        }),
        cards: deck_cards,
    };
    validate(&deck, true).map_err(invalid)?;
    Ok(deck)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::transfer::bdeck;
    use crate::transfer::markdown::parse;
    use crate::transfer::tests::{PNG, card};

    fn imported(question: &str, answer: &str) -> ImportedCard {
        ImportedCard { question: question.into(), answer: answer.into(), ..Default::default() }
    }

    fn record(id: &str, package_id: &str, position: i64) -> CardRecord {
        CardRecord {
            id: id.into(),
            uid: id.into(),
            package_id: package_id.into(),
            position,
            question: "Q".into(),
            answer: "A".into(),
            explanation: None,
            language: None,
            created_at: "2026-01-01T00:00:00.000Z".into(),
            tags: Vec::new(),
            review_level: 0,
            card_type: CardType::Card,
            choices: Vec::new(),
            image_data: None,
            answer_image_data: None,
            deck_content: None,
        }
    }

    fn package(id: &str, language: Option<&str>) -> PackageRecord {
        PackageRecord {
            id: id.into(),
            name: "Paquet".into(),
            created_at: "2026-01-01T00:00:00.000Z".into(),
            updated_at: "2026-01-01T00:00:00.000Z".into(),
            language: language.map(str::to_owned),
        }
    }

    #[test]
    fn create_records_trims_the_name_and_rejects_invalid_titles() {
        let source = ImportedPackage { title: "Valid".into(), cards: vec![imported("Q", "A")], uid: None, language: None };
        let now = Utc::now();
        let records = source.create_records("  Persisté  ", now).unwrap();
        assert_eq!(records.package.name, "Persisté");
        assert_eq!(records.cards[0].package_id, records.package.id);
        assert_eq!(records.cards[0].uid, records.cards[0].id);
        assert!(source.create_records("   ", now).unwrap_err().contains("entre 1 et 100 caractères"));
        assert!(source.create_records(&"x".repeat(101), now).is_err());
        assert!(source.create_records_with("Nom", &[], now).is_err());
        assert!(source.create_records_with("Nom", &[imported(" ", "A")], now).is_err());
    }

    #[test]
    fn from_deck_v2_keeps_deck_uids_as_package_and_card_identities() {
        let deck = DeckV2 { uid: "deck-a".into(), title: "Deck".into(), language: Some("fr".into()), cards: vec![card("c1", "Q", "A")] };
        let package = ImportedPackage::from_deck_v2(&deck).unwrap();
        let records = package.create_records(&package.title, Utc::now()).unwrap();
        assert_eq!(records.package.id, "DECK-A");
        assert_eq!(records.package.language.as_deref(), Some("fr"));
        assert_eq!(records.cards[0].uid, "C1");
        assert_eq!(records.cards[0].deck_content.as_ref().unwrap().uid, "C1");
        assert_ne!(records.cards[0].id, "C1");
    }

    #[test]
    fn from_records_preserves_stable_local_uids_and_literal_content() {
        let mut original = record("1244ac6d-5d71-47e7-9f62-7a1b0f0c0c01", "a11b57aa-fc23-4f85-91a6-f4342ad3b521", 0);
        original.question = "*literal* {{id}} `code`".into();
        original.answer = "Answer".into();
        original.explanation = Some("**explanation**".into());
        original.image_data = Some(STANDARD.encode(PNG));
        original.answer_image_data = Some(STANDARD.encode(PNG));
        let owner = package(&original.package_id, None);
        let deck = from_records(&owner, std::slice::from_ref(&original)).unwrap();
        let imported = bdeck::read(&bdeck::write(&deck, true).unwrap()).unwrap();
        let values = |value: &Option<String>| {
            parse(value.as_deref()).unwrap().into_iter().map(|token| token.value).collect::<String>()
        };
        assert_eq!(imported.uid, owner.id.to_uppercase());
        assert_eq!(imported.cards[0].uid, original.id.to_uppercase());
        assert_eq!(values(&imported.cards[0].question), original.question);
        assert_eq!(values(&imported.cards[0].answer), "Answer\n\n**explanation**");
        assert_eq!(imported.cards[0].elements.iter().filter(|element| matches!(element, DeckElement::Image(_))).count(), 2);
    }

    #[test]
    fn from_records_does_not_flatten_existing_v2_controls() {
        let mut stored = record("card-1", "P1", 0);
        let mut content = card("card-1", "**bold**", "");
        content.instructions = Some("`code`".into());
        content.answer = None;
        content.tags = vec!["tag".into()];
        content.elements = vec![DeckElement::Checkbox(DeckCheckbox {
            id: "OPTION".into(),
            kind: KIND_CHECKBOX,
            section: SECTION_QUESTION,
            label: "Option".into(),
            expected: Some(true),
        })];
        stored.deck_content = Some(content.clone());
        let deck = from_records(&package("P1", None), &[stored]).unwrap();
        assert_eq!(deck.cards[0], DeckCard { uid: "CARD-1".into(), ..content });
    }

    #[test]
    fn from_records_rejects_ambiguous_languages_rather_than_guessing() {
        let mut first = record("c1", "P1", 0);
        first.language = Some("fr".into());
        let mut second = record("c2", "P1", 1);
        second.language = Some("en".into());
        let cards = [first, second];
        assert!(matches!(from_records(&package("P1", None), &cards), Err(ExportError::InvalidData(_))));
        assert_eq!(from_records(&package("P1", Some("fr")), &cards).unwrap().language.as_deref(), Some("fr"));
    }

    #[test]
    fn plain_qcm_cards_become_radio_or_checkbox_controls() {
        let mut single = imported("Q", "");
        single.card_type = CardType::Qcm;
        single.choices = vec![
            CardChoice { text: "A".into(), is_correct: false },
            CardChoice { text: "B".into(), is_correct: true },
        ];
        let deck_card = from_plain_card(&single, "u1").unwrap();
        assert_eq!(deck_card.answer.as_deref(), Some("B"));
        assert!(matches!(&deck_card.elements[0], DeckElement::Choice(choice) if choice.expected.as_deref() == Some("OPTION2")));
        single.choices[0].is_correct = true;
        let deck_card = from_plain_card(&single, "u1").unwrap();
        assert_eq!(deck_card.elements.len(), 2);
        assert!(matches!(&deck_card.elements[1], DeckElement::Checkbox(checkbox) if checkbox.id == "CHOICE2"));
    }
}
