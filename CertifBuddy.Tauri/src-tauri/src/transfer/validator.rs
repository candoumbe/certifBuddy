use std::collections::{HashMap, HashSet};

use super::diagnostics::{DeckError, DeckResult};
use super::markdown::{MarkdownKind, parse};
use super::{DeckV2, MAXIMUM_CARDS, MAXIMUM_ELEMENTS_PER_CARD, MAXIMUM_FIELD_CHARACTERS, MAXIMUM_OPTIONS_PER_CONTROL, MAXIMUM_TOTAL_IMAGE_BYTES};
use crate::core::cards::{MAXIMUM_TAGS_PER_CARD, image_validation_error};
use crate::core::deck::{
    DeckCard, DeckChoice, DeckElement, KIND_CHECKBOX, KIND_IMAGE, KIND_RADIO, KIND_SELECT, LAYOUT_INLINE,
    LAYOUT_STACKED, SECTION_ANSWER, SECTION_QUESTION,
};
use crate::core::identifiers::{is_valid_identifier, is_valid_language_tag};

fn invalid(path: &str, detail: impl Into<String>, code: &str) -> DeckError {
    DeckError::invalid(code, detail, Some(path))
}

fn count_characters(value: &str) -> usize {
    value.chars().count()
}

fn is_blank(value: Option<&str>) -> bool {
    value.is_none_or(|value| value.trim().is_empty())
}

/// Port of `DeckV2Validator.Validate`.
pub fn validate(deck: &DeckV2, validate_business: bool) -> DeckResult<()> {
    validate_uid(&deck.uid, "$.uid")?;
    if deck.title.trim().is_empty() {
        return Err(invalid("$.title", "le titre ne peut pas être vide", "DECK_TITLE_INVALID"));
    }
    if let Some(language) = &deck.language {
        if !(2..=255).contains(&count_characters(language)) || !is_valid_language_tag(language) {
            return Err(invalid("$.language", "la balise BCP 47 est invalide", "DECK_LANGUAGE_INVALID"));
        }
    }
    if !(1..=MAXIMUM_CARDS).contains(&deck.cards.len()) {
        return Err(invalid(
            "$.cards",
            format!("le deck doit contenir de 1 à {MAXIMUM_CARDS} cartes"),
            "DECK_CARD_COUNT_INVALID",
        ));
    }
    let mut card_uids = HashSet::new();
    let mut total_image_bytes = 0u64;
    for (index, card) in deck.cards.iter().enumerate() {
        let result = validate_card(card, index, &mut total_image_bytes, validate_business).and_then(|()| {
            if card_uids.insert(card.uid.to_uppercase()) {
                Ok(())
            } else {
                Err(invalid(&format!("$.cards[{index}].uid"), "UID de carte dupliqué dans le deck", "UID_DUPLICATE"))
            }
        });
        result.map_err(|error| error.with_card(index, Some(card.uid.clone())))?;
    }
    Ok(())
}

fn validate_card(card: &DeckCard, index: usize, total_image_bytes: &mut u64, validate_business: bool) -> DeckResult<()> {
    let path = format!("$.cards[{index}]");
    validate_uid(&card.uid, &format!("{path}.uid"))?;
    validate_field_length(card.instructions.as_deref(), &format!("{path}.instructions"))?;
    validate_field_length(card.question.as_deref(), &format!("{path}.question"))?;
    validate_field_length(card.answer.as_deref(), &format!("{path}.answer"))?;
    if card.elements.len() > MAXIMUM_ELEMENTS_PER_CARD {
        return Err(invalid(&format!("{path}.elements"), "la liste d’éléments est invalide", "ELEMENT_COUNT_INVALID"));
    }
    if card.tags.len() > MAXIMUM_TAGS_PER_CARD {
        return Err(invalid(&format!("{path}.tags"), "la liste de tags est invalide", "TAG_INVALID"));
    }
    for tag in &card.tags {
        if tag.trim().is_empty() || count_characters(tag) > 64 {
            return Err(invalid(&format!("{path}.tags"), "un tag doit contenir de 1 à 64 caractères", "TAG_INVALID"));
        }
    }

    let mut elements: HashMap<&str, &DeckElement> = HashMap::new();
    for (element_index, element) in card.elements.iter().enumerate() {
        let element_path = format!("{path}.elements[{element_index}]");
        validate_id(element.id(), &format!("{element_path}.id"))?;
        if elements.insert(element.id(), element).is_some() {
            return Err(invalid(&format!("{element_path}.id"), "identifiant d’élément dupliqué", "IDENTIFIER_DUPLICATE"));
        }
        let kind = match element {
            DeckElement::Image(image) => image.kind,
            DeckElement::Checkbox(checkbox) => checkbox.kind,
            DeckElement::Choice(choice) => choice.kind,
        };
        if kind > KIND_SELECT {
            return Err(invalid(&element_path, "type d’élément inconnu", "ELEMENT_KIND_UNSUPPORTED"));
        }
        if element.section() > SECTION_ANSWER {
            return Err(invalid(&element_path, "section d’élément inconnue", "ELEMENT_SECTION_INVALID"));
        }
        match element {
            DeckElement::Image(image) => {
                if image.kind != KIND_IMAGE {
                    return Err(invalid(&element_path, "le type de l’image est incohérent", "ELEMENT_KIND_UNSUPPORTED"));
                }
                if image.asset_name.trim().is_empty() {
                    return Err(invalid(&element_path, "déclaration d’image invalide", "ELEMENT_INVALID"));
                }
                if let Some((code, message)) = image_validation_error(&image.image_data) {
                    return Err(invalid(&element_path, message, code));
                }
                *total_image_bytes += image.image_data.len() as u64;
                if *total_image_bytes > MAXIMUM_TOTAL_IMAGE_BYTES {
                    return Err(invalid(
                        &format!("{path}.elements"),
                        "les images cumulées dépassent 50 Mio",
                        "IMAGE_TOTAL_SIZE_EXCEEDED",
                    ));
                }
            }
            DeckElement::Checkbox(checkbox) => {
                if checkbox.kind != KIND_CHECKBOX {
                    return Err(invalid(
                        &element_path,
                        "le type de la case à cocher est incohérent",
                        "ELEMENT_KIND_UNSUPPORTED",
                    ));
                }
                if checkbox.section != SECTION_QUESTION {
                    return Err(invalid(
                        &element_path,
                        "la section de la case à cocher est invalide",
                        "ELEMENT_SECTION_INVALID",
                    ));
                }
                if checkbox.label.trim().is_empty() {
                    return Err(invalid(&element_path, "la case à cocher est invalide", "ELEMENT_INVALID"));
                }
            }
            DeckElement::Choice(control) => validate_control(control, &element_path)?,
        }
    }

    let mut referenced = HashSet::new();
    let question = normalize_and_validate_references(
        card.question.as_deref(),
        &format!("{path}.question"),
        SECTION_QUESTION,
        &elements,
        &mut referenced,
    )?;
    let answer = normalize_and_validate_references(
        card.answer.as_deref(),
        &format!("{path}.answer"),
        SECTION_ANSWER,
        &elements,
        &mut referenced,
    )?;
    validate_instructions(card.instructions.as_deref(), &format!("{path}.instructions"))?;

    if validate_business
        && is_blank(question.as_deref())
        && !card.elements.iter().any(|element| element.section() == SECTION_QUESTION)
    {
        return Err(invalid(&format!("{path}.question"), "la question composée est vide", "QUESTION_EMPTY"));
    }
    let has_explicit_answer = !is_blank(answer.as_deref())
        || card
            .elements
            .iter()
            .any(|element| matches!(element, DeckElement::Image(image) if image.section == SECTION_ANSWER));
    let controls: Vec<_> = card
        .elements
        .iter()
        .filter(|element| !matches!(element, DeckElement::Image(_)))
        .collect();
    if validate_business
        && !has_explicit_answer
        && (controls.is_empty()
            || controls.iter().any(|element| match element {
                DeckElement::Checkbox(checkbox) => checkbox.expected.is_none(),
                DeckElement::Choice(control) => control.expected.is_none(),
                DeckElement::Image(_) => false,
            }))
    {
        return Err(invalid(
            &format!("{path}.answer"),
            "la réponse composée est vide et ne peut pas être générée",
            "ANSWER_UNAVAILABLE",
        ));
    }
    Ok(())
}

fn validate_control(control: &DeckChoice, path: &str) -> DeckResult<()> {
    if control.section != SECTION_QUESTION {
        return Err(invalid(path, "la section du contrôle est invalide", "ELEMENT_SECTION_INVALID"));
    }
    if control.kind != KIND_RADIO && control.kind != KIND_SELECT {
        return Err(invalid(path, "le type du contrôle est invalide", "ELEMENT_KIND_UNSUPPORTED"));
    }
    if control.layout > LAYOUT_INLINE || (control.kind != KIND_RADIO && control.layout != LAYOUT_STACKED) {
        return Err(invalid(&format!("{path}.layout"), "la disposition du groupe radio est invalide", "ELEMENT_INVALID"));
    }
    if !(2..=MAXIMUM_OPTIONS_PER_CONTROL).contains(&control.options.len()) {
        return Err(invalid(&format!("{path}.options"), "le nombre d’options est invalide", "OPTION_COUNT_INVALID"));
    }
    let mut ids = HashSet::new();
    for option in &control.options {
        if option.label.trim().is_empty() {
            return Err(invalid(
                &format!("{path}.options"),
                "chaque option doit avoir un libellé",
                "OPTION_LABEL_INVALID",
            ));
        }
        validate_id(&option.id, &format!("{path}.options"))?;
        if !ids.insert(option.id.as_str()) {
            return Err(invalid(&format!("{path}.options"), "identifiant d’option dupliqué", "IDENTIFIER_DUPLICATE"));
        }
    }
    if let Some(expected) = &control.expected {
        if !is_canonical_id(expected) || !ids.contains(expected.as_str()) {
            return Err(invalid(&format!("{path}.expected"), "l’option attendue n’existe pas", "EXPECTED_OPTION_UNKNOWN"));
        }
    }
    Ok(())
}

fn normalize_and_validate_references(
    value: Option<&str>,
    path: &str,
    section: u8,
    elements: &HashMap<&str, &DeckElement>,
    referenced: &mut HashSet<String>,
) -> DeckResult<Option<String>> {
    let Some(value) = value else {
        return Ok(None);
    };
    let mut visible = String::new();
    for token in read_markdown(value, path)? {
        if token.kind == MarkdownKind::Reference {
            let id = token.value;
            if !is_canonical_id(&id) {
                return Err(invalid(path, "l’identifiant référencé doit être canonique", "IDENTIFIER_INVALID"));
            }
            let Some(element) = elements.get(id.as_str()) else {
                return Err(invalid(path, format!("la référence « {id} » est inconnue"), "REFERENCE_UNKNOWN"));
            };
            if element.section() != section {
                return Err(invalid(
                    path,
                    format!("la référence « {id} » est dans la mauvaise section"),
                    "REFERENCE_SECTION_MISMATCH",
                ));
            }
            if !referenced.insert(id.clone()) {
                return Err(invalid(
                    path,
                    format!("l’élément « {id} » est référencé plusieurs fois"),
                    "REFERENCE_DUPLICATE",
                ));
            }
        } else if token.kind != MarkdownKind::ListMarker {
            visible.push_str(&token.value);
        }
    }
    Ok(Some(visible))
}

fn validate_instructions(value: Option<&str>, path: &str) -> DeckResult<()> {
    if let Some(value) = value {
        if read_markdown(value, path)?.iter().any(|token| token.kind == MarkdownKind::Reference) {
            return Err(invalid(
                path,
                "les consignes ne peuvent pas insérer d’éléments",
                "INSTRUCTIONS_REFERENCE_FORBIDDEN",
            ));
        }
    }
    Ok(())
}

fn read_markdown(value: &str, path: &str) -> DeckResult<Vec<super::markdown::MarkdownToken>> {
    parse(Some(value)).map_err(|error| invalid(path, error.diagnostic.message, "MARKDOWN_REFERENCE_MALFORMED"))
}

fn validate_uid(uid: &str, path: &str) -> DeckResult<()> {
    if is_valid_identifier(uid) {
        Ok(())
    } else {
        Err(invalid(path, "l’UID doit respecter les règles d’identifiant ASCII", "UID_INVALID"))
    }
}

fn validate_id(id: &str, path: &str) -> DeckResult<()> {
    if is_canonical_id(id) {
        Ok(())
    } else {
        Err(invalid(path, "l’identifiant doit être canonique en majuscules ASCII", "IDENTIFIER_INVALID"))
    }
}

pub(crate) fn is_canonical_id(value: &str) -> bool {
    is_valid_identifier(value) && value == value.to_ascii_uppercase()
}

fn validate_field_length(value: Option<&str>, path: &str) -> DeckResult<()> {
    if value.is_some_and(|value| count_characters(value) > MAXIMUM_FIELD_CHARACTERS) {
        return Err(invalid(
            path,
            format!("un champ ne peut pas dépasser {MAXIMUM_FIELD_CHARACTERS} caractères"),
            "FIELD_TOO_LONG",
        ));
    }
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::core::deck::{DeckImage, DeckOption};
    use crate::transfer::tests::{PNG, card};

    #[test]
    fn identifies_invalid_image_declarations_and_cumulative_size() {
        let image = DeckElement::Image(DeckImage {
            id: "IMG".into(),
            kind: KIND_IMAGE,
            section: SECTION_QUESTION,
            asset_name: String::new(),
            alt: None,
            image_data: PNG.to_vec(),
        });
        let mut deck_card = card("Q1", "Q", "A");
        deck_card.elements = vec![image];
        let mut deck = DeckV2 { uid: "ROOT".into(), title: "Deck".into(), language: None, cards: vec![deck_card.clone()] };
        let error = validate(&deck, true).unwrap_err();
        assert_eq!(error.code(), "ELEMENT_INVALID");
        assert_eq!(error.diagnostic.card.as_ref().unwrap().uid.as_deref(), Some("Q1"));

        let mut padded = vec![0u8; super::super::MAXIMUM_IMAGE_BYTES];
        padded[..PNG.len()].copy_from_slice(PNG);
        deck_card.elements = (0..13)
            .map(|index| {
                DeckElement::Image(DeckImage {
                    id: format!("IMG{index}"),
                    kind: KIND_IMAGE,
                    section: SECTION_QUESTION,
                    asset_name: "image.png".into(),
                    alt: None,
                    image_data: padded.clone(),
                })
            })
            .collect();
        deck.cards = vec![deck_card];
        assert_eq!(validate(&deck, true).unwrap_err().code(), "IMAGE_TOTAL_SIZE_EXCEEDED");
    }

    #[test]
    fn rejects_case_insensitive_duplicate_card_uids_and_invalid_layouts() {
        let deck = DeckV2 {
            uid: "DECK".into(),
            title: "Deck".into(),
            language: None,
            cards: vec![card("card-a", "Q", "A"), card("CARD-A", "Q", "A")],
        };
        assert!(validate(&deck, false).unwrap_err().message.contains("dupliqué"));

        for (kind, layout) in [(KIND_RADIO, 42), (KIND_SELECT, LAYOUT_INLINE)] {
            let mut choice_card = card("CARD", "Q", "");
            choice_card.answer = None;
            choice_card.elements = vec![DeckElement::Choice(DeckChoice {
                id: "CHOICE".into(),
                kind,
                section: SECTION_QUESTION,
                label: None,
                options: vec![
                    DeckOption { id: "A".into(), label: "First".into() },
                    DeckOption { id: "B".into(), label: "Second".into() },
                ],
                expected: Some("A".into()),
                layout,
            })];
            let deck = DeckV2 { uid: "DECK".into(), title: "Deck".into(), language: None, cards: vec![choice_card] };
            assert_eq!(validate(&deck, false).unwrap_err().code(), "ELEMENT_INVALID");
        }
    }
}
