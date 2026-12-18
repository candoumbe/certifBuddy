//! Port of `BdeckSerializer`: the compiled `.bdeck` archive (ZIP with `manifest.json` and images).

use std::collections::{HashMap, HashSet};
use std::io::{Cursor, Read, Write};

use serde::Deserialize;
use zip::write::SimpleFileOptions;
use zip::{CompressionMethod, ZipArchive, ZipWriter};

use super::diagnostics::{DeckError, DeckResult};
use super::json::{self, JsonNode};
use super::validator::validate;
use super::{DeckV2, MAXIMUM_CARDS, MAXIMUM_COMPILED_SIZE_BYTES, MAXIMUM_ELEMENTS_PER_CARD, MAXIMUM_IMAGE_BYTES, MAXIMUM_OPTIONS_PER_CONTROL, MAXIMUM_TOTAL_IMAGE_BYTES};
use crate::core::deck::{
    DeckCard, DeckCheckbox, DeckChoice, DeckElement, DeckImage, DeckOption, KIND_CHECKBOX, KIND_IMAGE, KIND_RADIO,
    KIND_SELECT, LAYOUT_INLINE, LAYOUT_STACKED, SECTION_ANSWER, SECTION_QUESTION,
};
use crate::core::identifiers::is_valid_identifier;

const MANIFEST_ENTRY_NAME: &str = "manifest.json";
const FILE_VERSION: i32 = 1;

fn invalid(message: impl Into<String>) -> DeckError {
    DeckError::invalid("BDECK_INVALID", message, None)
}

fn invalid_code(message: impl Into<String>, code: &str) -> DeckError {
    DeckError::invalid(code, message, None)
}

/// `DeckIdentifier.Normalize`.
pub(crate) fn normalize_identifier(value: Option<&str>, path: &str) -> DeckResult<String> {
    match value {
        Some(value) if is_valid_identifier(value) => Ok(value.to_ascii_uppercase()),
        _ => Err(DeckError::invalid(
            "UID_INVALID",
            "l’identifiant doit commencer et finir par une lettre ASCII ou un chiffre, avec uniquement _ et - à l’intérieur",
            Some(path),
        )),
    }
}

fn image_entry_name(card_uid: &str, element_id: &str) -> String {
    format!("images/{card_uid}/{element_id}.bin")
}

fn section_text(section: u8) -> &'static str {
    if section == SECTION_QUESTION { "question" } else { "answer" }
}

/// Writes the manifest with the property order and escaping of v1 `System.Text.Json`.
fn manifest_json(deck: &DeckV2) -> String {
    let null = || "null".to_owned();
    let cards = deck
        .cards
        .iter()
        .map(|card| {
            let card_uid = card.uid.to_ascii_uppercase();
            let elements = card
                .elements
                .iter()
                .map(|element| {
                    let (id, kind, section, asset, alt, label, expected_boolean, expected, layout, options) = match element {
                        DeckElement::Image(image) => (
                            &image.id,
                            "image",
                            section_text(image.section),
                            json::string(&image_entry_name(&card_uid, &image.id)),
                            json::optional_string(image.alt.as_deref()),
                            null(),
                            null(),
                            null(),
                            None,
                            null(),
                        ),
                        DeckElement::Checkbox(checkbox) => (
                            &checkbox.id,
                            "checkbox",
                            "question",
                            null(),
                            null(),
                            json::string(&checkbox.label),
                            checkbox.expected.map_or_else(null, |value| value.to_string()),
                            null(),
                            None,
                            null(),
                        ),
                        DeckElement::Choice(control) => (
                            &control.id,
                            if control.kind == KIND_RADIO { "radio" } else { "select" },
                            "question",
                            null(),
                            null(),
                            json::optional_string(control.label.as_deref()),
                            null(),
                            json::optional_string(control.expected.as_deref()),
                            (control.kind == KIND_RADIO)
                                .then(|| if control.layout == LAYOUT_INLINE { "inline" } else { "stacked" }),
                            format!(
                                "[{}]",
                                control
                                    .options
                                    .iter()
                                    .map(|option| format!(
                                        "{{\"id\":{},\"label\":{}}}",
                                        json::string(&option.id),
                                        json::string(&option.label)
                                    ))
                                    .collect::<Vec<_>>()
                                    .join(",")
                            ),
                        ),
                    };
                    format!(
                        "{{\"id\":{},\"kind\":{},\"section\":{},\"asset\":{asset},\"alt\":{alt},\"label\":{label},\"expectedBoolean\":{expected_boolean},\"expected\":{expected}{},\"options\":{options}}}",
                        json::string(id),
                        json::string(kind),
                        json::string(section),
                        layout.map_or_else(String::new, |layout| format!(",\"layout\":{}", json::string(layout))),
                    )
                })
                .collect::<Vec<_>>()
                .join(",");
            format!(
                "{{\"uid\":{},\"instructions\":{},\"question\":{},\"answer\":{},\"tags\":[{}],\"elements\":[{elements}]}}",
                json::string(&card_uid),
                json::optional_string(card.instructions.as_deref()),
                json::optional_string(card.question.as_deref()),
                json::optional_string(card.answer.as_deref()),
                card.tags.iter().map(|tag| json::string(tag)).collect::<Vec<_>>().join(","),
            )
        })
        .collect::<Vec<_>>()
        .join(",");
    format!(
        "{{\"format\":\"certif-buddy-deck\",\"fileVersion\":{FILE_VERSION},\"schemaVersion\":2,\"uid\":{},\"title\":{},\"language\":{},\"cards\":[{cards}]}}",
        json::string(&deck.uid.to_ascii_uppercase()),
        json::string(&deck.title),
        json::optional_string(deck.language.as_deref()),
    )
}

/// Port of `BdeckSerializer.Write`.
pub fn write(deck: &DeckV2, validate_business: bool) -> DeckResult<Vec<u8>> {
    validate(deck, validate_business)?;
    let zip_error = |error: zip::result::ZipError| invalid(error.to_string());
    let io_error = |error: std::io::Error| invalid(error.to_string());
    let mut archive = ZipWriter::new(Cursor::new(Vec::new()));
    archive
        .start_file(
            MANIFEST_ENTRY_NAME,
            SimpleFileOptions::default().compression_method(CompressionMethod::Deflated),
        )
        .map_err(zip_error)?;
    archive.write_all(manifest_json(deck).as_bytes()).map_err(io_error)?;
    for card in &deck.cards {
        let card_uid = card.uid.to_ascii_uppercase();
        for element in &card.elements {
            if let DeckElement::Image(image) = element {
                archive
                    .start_file(
                        image_entry_name(&card_uid, &image.id),
                        SimpleFileOptions::default().compression_method(CompressionMethod::Stored),
                    )
                    .map_err(zip_error)?;
                archive.write_all(&image.image_data).map_err(io_error)?;
            }
        }
    }
    let output = archive.finish().map_err(zip_error)?.into_inner();
    if output.len() > MAXIMUM_COMPILED_SIZE_BYTES {
        return Err(invalid("Le fichier compilé dépasse 50 Mio."));
    }
    Ok(output)
}

#[derive(Deserialize, Default)]
#[serde(default, rename_all = "camelCase", deny_unknown_fields)]
struct DeckManifest {
    format: Option<String>,
    file_version: i32,
    schema_version: i32,
    uid: Option<String>,
    title: Option<String>,
    language: Option<String>,
    cards: Option<Vec<Option<CardManifest>>>,
}

#[derive(Deserialize, Default)]
#[serde(default, rename_all = "camelCase", deny_unknown_fields)]
struct CardManifest {
    uid: Option<String>,
    instructions: Option<String>,
    question: Option<String>,
    answer: Option<String>,
    tags: Option<Vec<Option<String>>>,
    elements: Option<Vec<Option<ElementManifest>>>,
}

#[derive(Deserialize, Default)]
#[serde(default, rename_all = "camelCase", deny_unknown_fields)]
struct ElementManifest {
    id: Option<String>,
    kind: Option<String>,
    section: Option<String>,
    asset: Option<String>,
    alt: Option<String>,
    label: Option<String>,
    expected_boolean: Option<bool>,
    expected: Option<String>,
    layout: Option<String>,
    options: Option<Vec<Option<OptionManifest>>>,
}

#[derive(Deserialize, Default)]
#[serde(default, rename_all = "camelCase", deny_unknown_fields)]
struct OptionManifest {
    id: Option<String>,
    label: Option<String>,
}

/// Port of `BdeckSerializer.Read`.
pub fn read(file_data: &[u8]) -> DeckResult<DeckV2> {
    if file_data.is_empty() || file_data.len() > MAXIMUM_COMPILED_SIZE_BYTES {
        return Err(invalid("Le fichier compilé doit faire au maximum 50 Mio."));
    }
    let wrap = |detail: String| {
        let message = format!("Le fichier compilé est invalide : {detail}");
        DeckError::invalid("BDECK_INVALID", message, None)
    };
    let mut archive = ZipArchive::new(Cursor::new(file_data)).map_err(|error| invalid(error.to_string()))?;
    if archive.has_duplicate_names() {
        return Err(invalid("Entrée compilée dupliquée."));
    }
    let mut entries: HashMap<String, (usize, u64)> = HashMap::new();
    for index in 0..archive.len() {
        let entry = archive.by_index_raw(index).map_err(|error| invalid(error.to_string()))?;
        let name = entry.name().map_err(|error| invalid(error.to_string()))?.into_owned();
        if entries.contains_key(&name) {
            return Err(invalid(format!("Entrée compilée dupliquée : {name}")));
        }
        if name.contains('\\')
            || name.starts_with('/')
            || name.split('/').any(|segment| matches!(segment, "" | "." | ".."))
        {
            return Err(invalid("Le fichier compilé contient un chemin d’entrée invalide."));
        }
        entries.insert(name, (index, entry.size()));
    }

    let manifest_entry = entries
        .get(MANIFEST_ENTRY_NAME)
        .filter(|(_, size)| *size <= MAXIMUM_COMPILED_SIZE_BYTES as u64)
        .copied()
        .ok_or_else(|| invalid("Le manifeste compilé est absent ou dépasse la limite."))?;
    let manifest_bytes = read_entry(&mut archive, MANIFEST_ENTRY_NAME, manifest_entry, MAXIMUM_COMPILED_SIZE_BYTES)?;
    let document: JsonNode = serde_json::from_slice(&manifest_bytes).map_err(|error| wrap(error.to_string()))?;
    if document.depth() > 32 {
        return Err(wrap(
            "The maximum configured depth of 32 has been exceeded. Cannot read next JSON object.".into(),
        ));
    }
    if let Some(path) = document.first_duplicate("$") {
        return Err(invalid(format!("{path} est déclaré plusieurs fois.")));
    }
    let manifest: DeckManifest = match document {
        JsonNode::Null => return Err(invalid("Le manifeste compilé est vide.")),
        document => serde_json::from_value(document.into_value()).map_err(|error| wrap(error.to_string()))?,
    };
    if manifest.format.as_deref() != Some("certif-buddy-deck") {
        return Err(invalid("Le type de fichier compilé n’est pas pris en charge."));
    }
    if manifest.file_version != FILE_VERSION {
        return Err(invalid_code(
            format!("La version du fichier compilé {} n’est pas prise en charge.", manifest.file_version),
            "BDECK_VERSION_UNSUPPORTED",
        ));
    }
    if manifest.schema_version != 2 {
        return Err(invalid_code(
            format!("La version de schéma {} n’est pas prise en charge.", manifest.schema_version),
            "BDECK_VERSION_UNSUPPORTED",
        ));
    }
    normalize_identifier(manifest.uid.as_deref(), "$.uid")?;
    let deck = from_manifest(manifest, &entries, &mut archive)?;
    validate(&deck, true)?;
    Ok(deck)
}

fn read_entry(
    archive: &mut ZipArchive<Cursor<&[u8]>>,
    name: &str,
    (index, length): (usize, u64),
    maximum_bytes: usize,
) -> DeckResult<Vec<u8>> {
    let too_large = || invalid(format!("L’entrée {name} dépasse la taille autorisée."));
    if length > maximum_bytes as u64 {
        return Err(too_large());
    }
    let entry = archive
        .by_index(index)
        .map_err(|error| invalid(format!("Le fichier compilé est invalide : {error}")))?;
    let mut output = Vec::with_capacity(length as usize);
    entry
        .take(maximum_bytes as u64 + 1)
        .read_to_end(&mut output)
        .map_err(|error| invalid(format!("Le fichier compilé est invalide : {error}")))?;
    if output.len() > maximum_bytes {
        return Err(too_large());
    }
    if output.len() as u64 != length {
        return Err(invalid(format!("La taille de l’entrée {name} est incohérente.")));
    }
    Ok(output)
}

fn from_manifest(
    manifest: DeckManifest,
    entries: &HashMap<String, (usize, u64)>,
    archive: &mut ZipArchive<Cursor<&[u8]>>,
) -> DeckResult<DeckV2> {
    let manifest_cards = manifest
        .cards
        .filter(|cards| (1..=MAXIMUM_CARDS).contains(&cards.len()))
        .ok_or_else(|| invalid_code("Le manifeste doit contenir de 1 à 5 000 cartes.", "DECK_CARD_COUNT_INVALID"))?;
    let mut image_paths: HashSet<String> = HashSet::from([MANIFEST_ENTRY_NAME.to_owned()]);
    let mut total_image_bytes = 0u64;
    let mut cards = Vec::with_capacity(manifest_cards.len());
    for (card_index, card) in manifest_cards.into_iter().enumerate() {
        let Some(CardManifest { uid: raw_uid, instructions, question, answer, tags: Some(tags), elements: Some(manifest_elements) }) = card
        else {
            return Err(invalid("Une carte compilée ne contient pas ses listes obligatoires."));
        };
        let uid = normalize_identifier(raw_uid.as_deref(), &format!("$.cards[{card_index}].uid"))?;
        let raw_uid = raw_uid.unwrap_or_default();
        if manifest_elements.len() > MAXIMUM_ELEMENTS_PER_CARD {
            return Err(invalid_code("La carte contient trop d’éléments.", "ELEMENT_COUNT_INVALID"));
        }
        let mut elements = Vec::with_capacity(manifest_elements.len());
        for element in manifest_elements {
            let element = element.ok_or_else(|| invalid_code("Le manifeste contient un élément nul.", "ELEMENT_INVALID"))?;
            let section = match element.section.as_deref() {
                Some("question") => SECTION_QUESTION,
                Some("answer") => SECTION_ANSWER,
                _ => {
                    return Err(invalid_code(
                        "La section d’un élément compilé est invalide.",
                        "ELEMENT_SECTION_INVALID",
                    ));
                }
            };
            if element.layout.is_some() && element.kind.as_deref() != Some("radio") {
                return Err(invalid_code("layout est réservé aux groupes radio.", "ELEMENT_INVALID"));
            }
            let id = element.id.clone().unwrap_or_default();
            match element.kind.as_deref() {
                Some("image") => {
                    // Previously compiled decks use the original UID casing in their image paths.
                    let expected_path = image_entry_name(&raw_uid, &id);
                    let entry = entries
                        .get(&expected_path)
                        .filter(|(_, size)| (1..=MAXIMUM_IMAGE_BYTES as u64).contains(size))
                        .filter(|_| element.asset.as_deref() == Some(expected_path.as_str()))
                        .copied()
                        .ok_or_else(|| invalid(format!("L’image de l’élément « {id} » est absente ou invalide.")))?;
                    if !image_paths.insert(expected_path.clone()) {
                        return Err(invalid("Une image compilée est référencée plusieurs fois."));
                    }
                    let image_data = read_entry(archive, &expected_path, entry, MAXIMUM_IMAGE_BYTES)?;
                    total_image_bytes += image_data.len() as u64;
                    if total_image_bytes > MAXIMUM_TOTAL_IMAGE_BYTES {
                        return Err(invalid_code(
                            "Les images compilées dépassent 50 Mio au total.",
                            "IMAGE_TOTAL_SIZE_EXCEEDED",
                        ));
                    }
                    elements.push(DeckElement::Image(DeckImage {
                        id,
                        kind: KIND_IMAGE,
                        section,
                        asset_name: expected_path,
                        alt: element.alt,
                        image_data,
                    }));
                }
                Some("checkbox") => {
                    if section != SECTION_QUESTION {
                        return Err(invalid_code("La section du contrôle est invalide.", "ELEMENT_SECTION_INVALID"));
                    }
                    elements.push(DeckElement::Checkbox(DeckCheckbox {
                        id,
                        kind: KIND_CHECKBOX,
                        section: SECTION_QUESTION,
                        label: element.label.unwrap_or_default(),
                        expected: element.expected_boolean,
                    }));
                }
                Some(kind @ ("radio" | "select")) => {
                    if section != SECTION_QUESTION {
                        return Err(invalid_code("La section du contrôle est invalide.", "ELEMENT_SECTION_INVALID"));
                    }
                    let options = element
                        .options
                        .filter(|options| (2..=MAXIMUM_OPTIONS_PER_CONTROL).contains(&options.len()))
                        .ok_or_else(|| invalid_code("Le nombre d’options est invalide.", "OPTION_COUNT_INVALID"))?
                        .into_iter()
                        .map(|option| {
                            option
                                .map(|option| DeckOption {
                                    id: option.id.unwrap_or_default(),
                                    label: option.label.unwrap_or_default(),
                                })
                                .ok_or_else(|| invalid_code("Une option est nulle.", "ELEMENT_INVALID"))
                        })
                        .collect::<DeckResult<Vec<_>>>()?;
                    let layout = match element.layout.as_deref() {
                        None | Some("stacked") => LAYOUT_STACKED,
                        Some("inline") => LAYOUT_INLINE,
                        Some(_) => {
                            return Err(invalid_code("La disposition du groupe radio est invalide.", "ELEMENT_INVALID"));
                        }
                    };
                    elements.push(DeckElement::Choice(DeckChoice {
                        id,
                        kind: if kind == "radio" { KIND_RADIO } else { KIND_SELECT },
                        section: SECTION_QUESTION,
                        label: element.label,
                        options,
                        expected: element.expected,
                        layout,
                    }));
                }
                kind => {
                    return Err(invalid_code(
                        format!("Type d’élément inconnu : {}", kind.unwrap_or_default()),
                        "ELEMENT_KIND_UNSUPPORTED",
                    ));
                }
            }
        }
        cards.push(DeckCard {
            uid,
            instructions,
            question,
            answer,
            elements,
            // A null tag is reported by the validator, exactly like a blank one.
            tags: tags.into_iter().map(Option::unwrap_or_default).collect(),
        });
    }
    if entries.keys().any(|name| !image_paths.contains(name)) {
        return Err(invalid("Le fichier compilé contient des entrées non déclarées."));
    }
    Ok(DeckV2 {
        uid: normalize_identifier(manifest.uid.as_deref(), "$.uid")?,
        title: manifest.title.unwrap_or_default(),
        language: manifest.language,
        cards,
    })
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;
    use crate::transfer::tests::{PNG, card};

    /// Rewrites `manifest.json` of a compiled deck, keeping its other entries.
    pub(crate) fn rewrite_manifest(
        compiled: &[u8],
        change: impl FnOnce(&mut serde_json::Value),
        rename: &[(&str, &str)],
    ) -> Vec<u8> {
        let mut source = ZipArchive::new(Cursor::new(compiled)).unwrap();
        let mut output = ZipWriter::new(Cursor::new(Vec::new()));
        let mut change = Some(change);
        for index in 0..source.len() {
            let mut entry = source.by_index(index).unwrap();
            let name = entry.name().unwrap().into_owned();
            let mut data = Vec::new();
            entry.read_to_end(&mut data).unwrap();
            if name == MANIFEST_ENTRY_NAME {
                let mut manifest: serde_json::Value = serde_json::from_slice(&data).unwrap();
                (change.take().unwrap())(&mut manifest);
                data = serde_json::to_vec(&manifest).unwrap();
            }
            let name = rename.iter().find(|(from, _)| *from == name).map_or(name.clone(), |(_, to)| (*to).to_owned());
            output.start_file(name, SimpleFileOptions::default()).unwrap();
            output.write_all(&data).unwrap();
        }
        output.finish().unwrap().into_inner()
    }

    fn radio_deck(layout: u8) -> DeckV2 {
        let mut radio_card = card("CARD", "Q", "");
        radio_card.answer = None;
        radio_card.elements = vec![DeckElement::Choice(DeckChoice {
            id: "CHOICE".into(),
            kind: KIND_RADIO,
            section: SECTION_QUESTION,
            label: None,
            options: vec![
                DeckOption { id: "A".into(), label: "First".into() },
                DeckOption { id: "B".into(), label: "Second".into() },
            ],
            expected: Some("A".into()),
            layout,
        })];
        DeckV2 { uid: "DECK".into(), title: "Deck".into(), language: None, cards: vec![radio_card] }
    }

    #[test]
    fn manifest_matches_the_v1_property_order_and_escaping() {
        let mut deck = radio_deck(LAYOUT_STACKED);
        deck.title = "Déck \"1\"".into();
        let json = manifest_json(&deck);
        assert_eq!(
            json,
            r#"{"format":"certif-buddy-deck","fileVersion":1,"schemaVersion":2,"uid":"DECK","title":"D\u00E9ck \u00221\u0022","language":null,"cards":[{"uid":"CARD","instructions":null,"question":"Q","answer":null,"tags":[],"elements":[{"id":"CHOICE","kind":"radio","section":"question","asset":null,"alt":null,"label":null,"expectedBoolean":null,"expected":"A","layout":"stacked","options":[{"id":"A","label":"First"},{"id":"B","label":"Second"}]}]}]}"#
        );
    }

    #[test]
    fn radio_layout_survives_compilation_and_missing_or_invalid_layouts_are_handled() {
        for layout in [LAYOUT_STACKED, LAYOUT_INLINE] {
            let deck = radio_deck(layout);
            assert_eq!(read(&write(&deck, true).unwrap()).unwrap(), deck);
        }
        let compiled = write(&radio_deck(LAYOUT_STACKED), true).unwrap();
        let without = rewrite_manifest(
            &compiled,
            |manifest| {
                manifest["cards"][0]["elements"][0].as_object_mut().unwrap().remove("layout");
            },
            &[],
        );
        assert_eq!(read(&without).unwrap(), radio_deck(LAYOUT_STACKED));
        let horizontal = rewrite_manifest(
            &compiled,
            |manifest| manifest["cards"][0]["elements"][0]["layout"] = "horizontal".into(),
            &[],
        );
        assert_eq!(read(&horizontal).unwrap_err().code(), "ELEMENT_INVALID");
    }

    #[test]
    fn write_rejects_invalid_radio_layouts_even_without_business_validation() {
        let mut select = radio_deck(LAYOUT_INLINE);
        if let DeckElement::Choice(choice) = &mut select.cards[0].elements[0] {
            choice.kind = KIND_SELECT;
        }
        for deck in [radio_deck(42), select] {
            assert_eq!(write(&deck, false).unwrap_err().code(), "ELEMENT_INVALID");
        }
    }

    #[test]
    fn read_normalizes_previously_compiled_guid_uids_without_losing_their_images() {
        let deck_uid = "a11b57aa-fc23-4f85-91a6-f4342ad3b521";
        let card_uid = "b22b57aa-fc23-4f85-91a6-f4342ad3b522";
        let mut image_card = card(card_uid, "Q", "A");
        image_card.elements = vec![DeckElement::Image(DeckImage {
            id: "IMAGE".into(),
            kind: KIND_IMAGE,
            section: SECTION_QUESTION,
            asset_name: "image.png".into(),
            alt: None,
            image_data: PNG.to_vec(),
        })];
        let deck = DeckV2 { uid: deck_uid.into(), title: "Legacy compiled".into(), language: None, cards: vec![image_card] };
        let old_path = format!("images/{card_uid}/IMAGE.bin");
        let compiled = rewrite_manifest(
            &write(&deck, true).unwrap(),
            |manifest| {
                manifest["uid"] = deck_uid.into();
                manifest["cards"][0]["uid"] = card_uid.into();
                manifest["cards"][0]["elements"][0]["asset"] = old_path.clone().into();
            },
            &[(&format!("images/{}/IMAGE.bin", card_uid.to_uppercase()), &old_path)],
        );
        let restored = read(&compiled).unwrap();
        assert_eq!(restored.uid, deck_uid.to_uppercase());
        assert_eq!(restored.cards[0].uid, card_uid.to_uppercase());
        match &restored.cards[0].elements[0] {
            DeckElement::Image(image) => assert_eq!(image.image_data, PNG),
            other => panic!("{other:?}"),
        }
    }

    #[test]
    fn read_rejects_a_compiled_control_in_the_answer_and_structural_problems() {
        let mut checkbox_card = card("CARD", "Q", "");
        checkbox_card.answer = None;
        checkbox_card.elements = vec![DeckElement::Checkbox(DeckCheckbox {
            id: "ENABLED".into(),
            kind: KIND_CHECKBOX,
            section: SECTION_QUESTION,
            label: "Enabled".into(),
            expected: Some(true),
        })];
        let deck = DeckV2 { uid: "DECK".into(), title: "Deck".into(), language: None, cards: vec![checkbox_card] };
        let compiled = write(&deck, true).unwrap();
        assert_eq!(read(&compiled).unwrap(), deck);
        let moved = rewrite_manifest(&compiled, |manifest| manifest["cards"][0]["elements"][0]["section"] = "answer".into(), &[]);
        assert_eq!(read(&moved).unwrap_err().code(), "ELEMENT_SECTION_INVALID");
        let unknown = rewrite_manifest(&compiled, |manifest| manifest["extra"] = 1.into(), &[]);
        assert!(read(&unknown).unwrap_err().message.starts_with("Le fichier compilé est invalide : "));
        let version = rewrite_manifest(&compiled, |manifest| manifest["fileVersion"] = 2.into(), &[]);
        assert_eq!(read(&version).unwrap_err().code(), "BDECK_VERSION_UNSUPPORTED");
        assert_eq!(read(b"{}").unwrap_err().code(), "BDECK_INVALID");
        assert!(read(&[]).is_err());
    }

    #[test]
    fn read_rejects_duplicate_manifest_properties() {
        let compiled = write(&DeckV2 { uid: "D".into(), title: "T".into(), language: None, cards: vec![card("C", "Q", "A")] }, true).unwrap();
        let mut source = ZipArchive::new(Cursor::new(compiled.as_slice())).unwrap();
        let mut manifest = String::new();
        source.by_name(MANIFEST_ENTRY_NAME).unwrap().read_to_string(&mut manifest).unwrap();
        let duplicated = manifest.replacen("\"title\":\"T\"", "\"title\":\"T\",\"title\":\"U\"", 1);
        let mut output = ZipWriter::new(Cursor::new(Vec::new()));
        output.start_file(MANIFEST_ENTRY_NAME, SimpleFileOptions::default()).unwrap();
        output.write_all(duplicated.as_bytes()).unwrap();
        let error = read(&output.finish().unwrap().into_inner()).unwrap_err();
        assert_eq!(error.message, "$.title est déclaré plusieurs fois.");
    }
}
