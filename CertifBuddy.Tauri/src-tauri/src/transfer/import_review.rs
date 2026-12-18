//! Port of `PackageImportReview` and `ReviewedImportCard` (the import preview with corrections).

use chrono::{DateTime, Utc};

use super::imported_package::{ImportedCard, ImportedPackage, PackageImportRecords};
use crate::core::cards::{CardType, derive_answer};
use crate::core::text::{format, text};

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ReviewedImportCard {
    pub index: usize,
    pub original: ImportedCard,
    pub question: String,
    pub answer: String,
    pub is_excluded: bool,
    language: String,
}

impl ReviewedImportCard {
    pub fn display_label(&self) -> String {
        format("CardLabel", &self.language, &[&(self.index + 1)])
    }

    pub fn question_diagnostic(&self) -> String {
        if self.question.trim().is_empty() && self.original.image_data.is_none() {
            format!("$.cards[{}].question: {}", self.index, text("QuestionRequired", &self.language))
        } else {
            String::new()
        }
    }

    pub fn answer_diagnostic(&self) -> String {
        if self.answer.trim().is_empty() && self.original.card_type != CardType::Qcm {
            format!("$.cards[{}].answer: {}", self.index, text("AnswerRequired", &self.language))
        } else {
            String::new()
        }
    }

    pub fn diagnostic(&self) -> String {
        [self.question_diagnostic(), self.answer_diagnostic()]
            .into_iter()
            .filter(|diagnostic| !diagnostic.is_empty())
            .collect::<Vec<_>>()
            .join("\r\n")
    }

    pub fn is_valid(&self) -> bool {
        self.question_diagnostic().is_empty() && self.answer_diagnostic().is_empty()
    }

    pub fn is_corrected(&self) -> bool {
        self.is_valid() && (self.question != self.original.question || self.answer != self.original.answer)
    }

    pub fn status(&self) -> String {
        let key = if self.is_excluded {
            "CardExcluded"
        } else if !self.is_valid() {
            "CardInvalid"
        } else if self.is_corrected() {
            "CardCorrected"
        } else {
            "CardValid"
        };
        text(key, &self.language)
    }

    fn to_imported_card(&self) -> ImportedCard {
        ImportedCard {
            question: self.question.clone(),
            answer: if self.original.card_type == CardType::Qcm && self.answer.trim().is_empty() {
                derive_answer(&self.original.choices)
            } else {
                self.answer.clone()
            },
            ..self.original.clone()
        }
    }
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct PackageImportReview {
    pub title: String,
    pub cards: Vec<ReviewedImportCard>,
    language: String,
}

impl PackageImportReview {
    pub fn new(package: &ImportedPackage, language: &str) -> Self {
        let language = if language == "en" { "en" } else { "fr" }.to_owned();
        Self {
            title: package.title.clone(),
            cards: package
                .cards
                .iter()
                .enumerate()
                .map(|(index, card)| ReviewedImportCard {
                    index,
                    original: card.clone(),
                    question: card.question.clone(),
                    answer: card.answer.clone(),
                    is_excluded: false,
                    language: language.clone(),
                })
                .collect(),
            language,
        }
    }

    pub fn valid_count(&self) -> usize {
        self.cards.iter().filter(|card| !card.is_excluded && card.is_valid() && !card.is_corrected()).count()
    }

    pub fn corrected_count(&self) -> usize {
        self.cards.iter().filter(|card| !card.is_excluded && card.is_corrected()).count()
    }

    pub fn excluded_count(&self) -> usize {
        self.cards.iter().filter(|card| card.is_excluded).count()
    }

    pub fn invalid_count(&self) -> usize {
        self.cards.iter().filter(|card| !card.is_excluded && !card.is_valid()).count()
    }

    pub fn accepted_count(&self) -> usize {
        self.valid_count() + self.corrected_count()
    }

    pub fn can_confirm(&self) -> bool {
        self.accepted_count() > 0 && self.invalid_count() == 0
    }

    pub fn summary(&self) -> String {
        let counts = [
            self.accepted_count(),
            self.valid_count(),
            self.corrected_count(),
            self.excluded_count(),
            self.invalid_count(),
            self.cards.len(),
        ];
        let english = self.language == "en";
        let plural = |count: usize| if english || count == 1 { "" } else { "s" };
        let arguments: Vec<String> = counts
            .iter()
            .flat_map(|count| [count.to_string(), plural(*count).to_owned()])
            .collect();
        let arguments: Vec<&dyn std::fmt::Display> = arguments.iter().map(|value| value as &dyn std::fmt::Display).collect();
        format("ImportSummary", &self.language, &arguments)
    }

    /// `PackageImportReview.CreateRecords`; the error is the v1 exception message.
    pub fn create_records(&self, package_name: &str, imported_at: DateTime<Utc>) -> Result<PackageImportRecords, String> {
        if !self.can_confirm() {
            return Err(text("FixOrExcludeCards", &self.language));
        }
        let accepted: Vec<ImportedCard> =
            self.cards.iter().filter(|card| !card.is_excluded).map(ReviewedImportCard::to_imported_card).collect();
        let package = ImportedPackage { title: self.title.clone(), cards: accepted.clone(), uid: None, language: None };
        package.create_records_with(package_name, &accepted, imported_at)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::transfer::tests::PNG;

    fn review(cards: &[(&str, &str)], language: &str) -> PackageImportReview {
        let package = ImportedPackage {
            title: "À vérifier".into(),
            cards: cards
                .iter()
                .map(|(question, answer)| ImportedCard {
                    question: (*question).into(),
                    answer: (*answer).into(),
                    ..Default::default()
                })
                .collect(),
            uid: None,
            language: None,
        };
        PackageImportReview::new(&package, language)
    }

    #[test]
    fn blank_fields_report_card_paths_and_block_confirmation() {
        let review = review(&[("  ", "\t"), ("Q", "A")], "fr");
        assert_eq!(
            (review.accepted_count(), review.valid_count(), review.corrected_count(), review.excluded_count(), review.invalid_count()),
            (1, 1, 0, 0, 1)
        );
        assert!(!review.can_confirm());
        assert!(review.cards[0].question_diagnostic().contains("$.cards[0].question"));
        assert!(review.cards[0].answer_diagnostic().contains("$.cards[0].answer"));
        assert!(review.cards[0].status().contains("Invalide"));
    }

    #[test]
    fn correcting_required_fields_updates_diagnostics_and_summary() {
        let mut review = review(&[("", "  ")], "fr");
        review.cards[0].question = "Question corrigée".into();
        review.cards[0].answer = "Réponse corrigée".into();
        assert!(review.can_confirm());
        assert_eq!((review.accepted_count(), review.valid_count(), review.corrected_count()), (1, 0, 1));
        assert_eq!(review.cards[0].diagnostic(), "");
        assert_eq!(review.cards[0].status(), "Corrigée");
        assert!(review.summary().contains("1 corrigée"));
    }

    #[test]
    fn excluding_invalid_cards_allows_confirmation_and_records_keep_source_order() {
        let mut review = review(&[("Q1", "A1"), ("", "A2"), ("Q3", "A3")], "fr");
        review.cards[1].question = "Question corrigée".into();
        review.cards[2].is_excluded = true;
        assert_eq!(review.cards[2].status(), "Exclue");
        let records = review.create_records("Paquet vérifié", Utc::now()).unwrap();
        assert_eq!(records.package.name, "Paquet vérifié");
        assert_eq!(
            records.cards.iter().map(|card| (card.question.as_str(), card.answer.as_str(), card.position)).collect::<Vec<_>>(),
            vec![("Q1", "A1", 0), ("Question corrigée", "A2", 1)]
        );
        assert_eq!(review.cards[1].original.question, "");
    }

    #[test]
    fn image_only_questions_are_valid_and_keep_their_images() {
        let package = ImportedPackage {
            title: "Paquet illustré".into(),
            cards: vec![ImportedCard {
                answer: "Réponse".into(),
                image_data: Some(PNG.to_vec()),
                answer_image_data: Some(PNG.to_vec()),
                ..Default::default()
            }],
            uid: None,
            language: None,
        };
        let review = PackageImportReview::new(&package, "fr");
        assert_eq!(review.cards[0].question_diagnostic(), "");
        let records = review.create_records("Paquet illustré", Utc::now()).unwrap();
        assert_eq!(records.cards[0].question, "");
        assert_eq!(records.cards[0].image_data.as_deref(), Some(PNG));
        assert_eq!(records.cards[0].answer_image_data.as_deref(), Some(PNG));
    }

    #[test]
    fn cannot_confirm_invalid_or_all_excluded_cards_and_reverting_removes_the_correction() {
        let mut review = review(&[("", "A")], "fr");
        assert!(review.create_records("Paquet", Utc::now()).is_err());
        review.cards[0].question = "Question réparée".into();
        assert_eq!(review.corrected_count(), 1);
        review.cards[0].question = String::new();
        assert_eq!((review.corrected_count(), review.invalid_count()), (0, 1));
        review.cards[0].is_excluded = true;
        assert!(!review.can_confirm());
        assert_eq!((review.accepted_count(), review.excluded_count()), (0, 1));
        assert!(review.create_records("Paquet", Utc::now()).is_err());
    }

    #[test]
    fn english_localizes_the_preview_without_changing_imported_content() {
        let mut review = review(&[("  ", "Réponse"), ("Question valide", "Answer")], "en");
        assert_eq!(review.cards[0].display_label(), "Card 1");
        assert_eq!(review.cards[0].status(), "Invalid — correct the question and answer, or exclude this card.");
        assert_eq!(review.cards[0].question_diagnostic(), "$.cards[0].question: the question must contain text or an image.");
        assert_eq!(review.summary(), "1 accepted (1 valid, 0 corrected), 0 excluded, 1 invalid out of 2 cards.");
        review.cards[0].question = "Corrected question".into();
        assert_eq!(review.cards[0].original.question, "  ");
    }
}
