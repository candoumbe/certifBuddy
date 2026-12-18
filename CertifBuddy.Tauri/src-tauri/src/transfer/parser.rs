//! Port of `DeckV2Parser`: the YAML deck v2 source format.

use std::collections::{HashMap, HashSet};
use std::path::{Path, PathBuf};

use yaml_rust2::parser::{Event, Parser};
use yaml_rust2::scanner::{Marker, ScanError, TScalarStyle};

use super::diagnostics::{DeckError, DeckResult};
use super::markdown::{self, MarkdownKind, MarkdownToken};
use super::{DeckV2, MAXIMUM_CARDS, MAXIMUM_ELEMENTS_PER_CARD, MAXIMUM_FIELD_CHARACTERS, MAXIMUM_IMAGE_BYTES, MAXIMUM_OPTIONS_PER_CONTROL, MAXIMUM_SOURCE_SIZE_BYTES, MAXIMUM_TOTAL_IMAGE_BYTES, new_guid};
use crate::core::cards::{MAXIMUM_TAGS_PER_CARD, image_validation_error};
use crate::core::deck::{
    DeckCard, DeckCheckbox, DeckChoice, DeckElement, DeckImage, DeckOption, KIND_CHECKBOX, KIND_IMAGE, KIND_RADIO,
    KIND_SELECT, LAYOUT_INLINE, LAYOUT_STACKED, SECTION_ANSWER, SECTION_QUESTION,
};
use crate::core::identifiers::{is_valid_identifier, is_valid_language_tag};

#[derive(Debug)]
enum NodeKind {
    Scalar(String, TScalarStyle),
    Sequence(Vec<Node>),
    Mapping(Vec<(Node, Node)>),
}

/// A YAML node with its one-based start position, like a YamlDotNet `YamlNode`.
#[derive(Debug)]
struct Node {
    kind: NodeKind,
    line: usize,
    column: usize,
}

fn line_of(marker: &Marker) -> usize {
    marker.line()
}

fn column_of(marker: &Marker) -> usize {
    marker.col() + 1
}

fn invalid(path: &str, detail: impl Into<String>, source: &Node, code: &str) -> DeckError {
    DeckError::source(path, Some(source.line), detail, code, Some(source.column))
}

fn structure(path: &str, detail: impl Into<String>, source: &Node) -> DeckError {
    invalid(path, detail, source, "YAML_STRUCTURE_INVALID")
}

fn count_characters(value: &str) -> usize {
    value.chars().count()
}

/// Port of `DeckV2Parser.Parse`.
pub fn parse(yaml_utf8: &[u8], image_directory: &Path, validate_business: bool) -> DeckResult<DeckV2> {
    if yaml_utf8.len() > MAXIMUM_SOURCE_SIZE_BYTES {
        return Err(DeckError::source("$", None, "le fichier YAML dépasse 50 Mio", "YAML_TOO_LARGE", None));
    }
    let yaml = std::str::from_utf8(yaml_utf8).map_err(|error| {
        DeckError::source("$", None, format!("UTF-8 invalide : {error}"), "YAML_INVALID_UTF8", None)
    })?;
    let events = read_events(yaml.strip_prefix('\u{feff}').unwrap_or(yaml))?;
    let mut documents = build_documents(&events)?;
    if documents.len() != 1 {
        return Err(DeckError::source("$", None, "un document YAML unique est attendu", "YAML_SYNTAX_INVALID", None));
    }
    let root = documents.remove(0);
    match read_deck(&root, image_directory, validate_business) {
        Ok(deck) => Ok(deck),
        Err(error) if error.source_path.is_some() => Err(add_source_context(error, &root)),
        Err(error) => {
            let code = error.code().to_owned();
            Err(DeckError::source("$", None, error.message, &code, None))
        }
    }
}

/// Port of `DeckV2Parser.CompileFile`.
pub fn compile_file(yaml_path: &Path, image_directory: &Path, validate_business: bool) -> DeckResult<DeckV2> {
    let unreadable = |error: std::io::Error| {
        let code = if error.kind() == std::io::ErrorKind::NotFound { "INPUT_NOT_FOUND" } else { "INPUT_READ_FAILED" };
        DeckError::source("$", None, format!("fichier YAML illisible : {error}"), code, None)
    };
    let metadata = std::fs::metadata(yaml_path).map_err(unreadable)?;
    if metadata.len() > MAXIMUM_SOURCE_SIZE_BYTES as u64 {
        return Err(DeckError::source("$", None, "le fichier YAML dépasse 50 Mio", "YAML_TOO_LARGE", None));
    }
    let bytes = std::fs::read(yaml_path).map_err(unreadable)?;
    parse(&bytes, image_directory, validate_business)
}

fn syntax_error(error: &ScanError) -> DeckError {
    let marker = error.marker();
    if error.info().contains("recursion limit exceeded") {
        return DeckError::source(
            "$",
            Some(line_of(marker)),
            "la profondeur YAML dépasse 64",
            "YAML_DEPTH_EXCEEDED",
            Some(column_of(marker)),
        );
    }
    if error.info().contains("unknown anchor") {
        return DeckError::source(
            "$",
            Some(line_of(marker)),
            "les ancres et alias YAML ne sont pas pris en charge",
            "YAML_ALIAS_UNSUPPORTED",
            Some(column_of(marker)),
        );
    }
    DeckError::source(
        "$",
        Some(line_of(marker)),
        format!("syntaxe YAML invalide : {}", error.info()),
        "YAML_SYNTAX_INVALID",
        Some(column_of(marker)),
    )
}

/// Reads every event while rejecting anchors, aliases, explicit tags and excessive depth,
/// like v1 `CheckYamlEvents`, before any node graph is built.
fn read_events(yaml: &str) -> DeckResult<Vec<(Event, Marker)>> {
    let mut parser = Parser::new_from_str(yaml);
    let mut events = Vec::new();
    let mut depth = 0usize;
    loop {
        let (event, marker) = parser.next_token().map_err(|error| syntax_error(&error))?;
        let line = Some(line_of(&marker));
        let column = Some(column_of(&marker));
        let (anchor, tagged) = match &event {
            Event::Alias(_) => (1, false),
            Event::Scalar(_, _, anchor, tag) => (*anchor, tag.is_some()),
            Event::SequenceStart(anchor, tag) | Event::MappingStart(anchor, tag) => (*anchor, tag.is_some()),
            _ => (0, false),
        };
        if anchor != 0 {
            return Err(DeckError::source(
                "$",
                line,
                "les ancres et alias YAML ne sont pas pris en charge",
                "YAML_ALIAS_UNSUPPORTED",
                column,
            ));
        }
        if tagged {
            return Err(DeckError::source(
                "$",
                line,
                "les tags YAML explicites ne sont pas pris en charge",
                "YAML_TAG_UNSUPPORTED",
                column,
            ));
        }
        match event {
            Event::MappingStart(..) | Event::SequenceStart(..) => {
                depth += 1;
                if depth > 64 {
                    return Err(DeckError::source("$", line, "la profondeur YAML dépasse 64", "YAML_DEPTH_EXCEEDED", column));
                }
            }
            Event::MappingEnd | Event::SequenceEnd => depth -= 1,
            _ => {}
        }
        let end = event == Event::StreamEnd;
        events.push((event, marker));
        if end {
            return Ok(events);
        }
    }
}

fn build_documents(events: &[(Event, Marker)]) -> DeckResult<Vec<Node>> {
    let mut documents = Vec::new();
    let mut index = 0;
    while index < events.len() {
        if events[index].0 == Event::DocumentStart {
            index += 1;
            documents.push(build_node(events, &mut index)?);
        } else {
            index += 1;
        }
    }
    Ok(documents)
}

fn build_node(events: &[(Event, Marker)], index: &mut usize) -> DeckResult<Node> {
    let (event, marker) = &events[*index];
    *index += 1;
    let (mut line, mut column) = (line_of(marker), column_of(marker));
    let kind = match event {
        Event::Scalar(value, style, _, _) => NodeKind::Scalar(value.clone(), *style),
        Event::SequenceStart(..) => {
            let mut children = Vec::new();
            while events[*index].0 != Event::SequenceEnd {
                children.push(build_node(events, index)?);
            }
            *index += 1;
            if let Some(first) = children.first() {
                (line, column) = (line, column).min((first.line, first.column));
            }
            NodeKind::Sequence(children)
        }
        Event::MappingStart(..) => {
            let mut children: Vec<(Node, Node)> = Vec::new();
            while events[*index].0 != Event::MappingEnd {
                let key = build_node(events, index)?;
                if let NodeKind::Scalar(name, _) = &key.kind {
                    if children.iter().any(|(existing, _)| matches!(&existing.kind, NodeKind::Scalar(other, _) if other == name)) {
                        return Err(DeckError::source(
                            "$",
                            Some(key.line),
                            format!("syntaxe YAML invalide : (Line: {}, Col: {}): Duplicate key", key.line, key.column),
                            "YAML_SYNTAX_INVALID",
                            Some(key.column),
                        ));
                    }
                }
                let value = build_node(events, index)?;
                children.push((key, value));
            }
            *index += 1;
            // yaml-rust2 marks a block mapping after its first key; YamlDotNet starts it at that key.
            if let Some((first, _)) = children.first() {
                (line, column) = (line, column).min((first.line, first.column));
            }
            NodeKind::Mapping(children)
        }
        other => {
            return Err(DeckError::source(
                "$",
                Some(line),
                format!("syntaxe YAML invalide : {other:?}"),
                "YAML_SYNTAX_INVALID",
                Some(column),
            ));
        }
    };
    Ok(Node { kind, line, column })
}

fn read_deck(root: &Node, image_directory: &Path, validate_business: bool) -> DeckResult<DeckV2> {
    let mapping = require_mapping(root, "$")?;
    ensure_known_properties(root, &["schemaVersion", "uid", "title", "language", "cards"], "$")?;
    let version = read_integer(required(root, mapping, "schemaVersion", "$", "YAML_FIELD_MISSING")?, "$.schemaVersion")?;
    if version != 2 {
        return Err(invalid("$.schemaVersion", "la version attendue est 2", root, "SCHEMA_VERSION_UNSUPPORTED"));
    }
    let title = read_required_string(required(root, mapping, "title", "$", "YAML_FIELD_MISSING")?, "$.title")?;
    if title.trim().is_empty() {
        return Err(invalid("$.title", "le titre ne peut pas être vide", root, "DECK_TITLE_INVALID"));
    }
    let deck_uid = read_uid(mapping, "$")?;
    let language = optional_string(mapping, "language", "$")?;
    if let Some(language) = &language {
        if !(2..=255).contains(&count_characters(language)) || !is_valid_language_tag(language) {
            return Err(invalid("$.language", "la balise BCP 47 est invalide", root, "DECK_LANGUAGE_INVALID"));
        }
    }
    let cards_node = required(root, mapping, "cards", "$", "YAML_FIELD_MISSING")?;
    let cards_sequence = require_sequence(cards_node, "$.cards", "YAML_STRUCTURE_INVALID")?;
    if !(1..=MAXIMUM_CARDS).contains(&cards_sequence.len()) {
        return Err(invalid(
            "$.cards",
            format!("le deck doit contenir de 1 à {MAXIMUM_CARDS} cartes"),
            cards_node,
            "DECK_CARD_COUNT_INVALID",
        ));
    }
    let image_root = image_root(image_directory)?;
    let mut total_image_bytes = 0u64;
    let mut card_uids = HashSet::new();
    let mut cards = Vec::with_capacity(cards_sequence.len());
    for (index, node) in cards_sequence.iter().enumerate() {
        let path = format!("$.cards[{index}]");
        let card = read_card(node, &path, &image_root, &mut total_image_bytes, validate_business)?;
        if !card_uids.insert(card.uid.clone()) {
            return Err(invalid(&format!("{path}.uid"), "UID de carte dupliqué dans le deck", node, "UID_DUPLICATE"));
        }
        cards.push(card);
    }
    Ok(DeckV2 { uid: deck_uid, title, language, cards })
}

fn read_card(
    node: &Node,
    path: &str,
    image_root: &Path,
    total_image_bytes: &mut u64,
    validate_business: bool,
) -> DeckResult<DeckCard> {
    let mapping = require_mapping(node, path)?;
    ensure_known_properties(node, &["uid", "instructions", "question", "answer", "elements", "tags"], path)?;
    let uid = read_uid(mapping, path)?;
    let instructions = optional_string(mapping, "instructions", path)?;
    let question = optional_string(mapping, "question", path)?;
    let answer = optional_string(mapping, "answer", path)?;
    validate_field_length(instructions.as_deref(), &format!("{path}.instructions"), node)?;
    validate_field_length(question.as_deref(), &format!("{path}.question"), node)?;
    validate_field_length(answer.as_deref(), &format!("{path}.answer"), node)?;
    let elements = read_elements(node, mapping, path, image_root, total_image_bytes)?;
    let tags = read_tags(mapping, path)?;
    let (question, answer) =
        validate_card_content(path, question, answer, instructions.as_deref(), &elements, node, validate_business)?;
    Ok(DeckCard { uid, instructions, question, answer, elements, tags })
}

fn read_elements(
    _card: &Node,
    card: &[(Node, Node)],
    card_path: &str,
    image_root: &Path,
    total_image_bytes: &mut u64,
) -> DeckResult<Vec<DeckElement>> {
    let Some(elements_node) = try_get(card, "elements") else {
        return Ok(Vec::new());
    };
    let sequence = require_sequence(elements_node, &format!("{card_path}.elements"), "YAML_STRUCTURE_INVALID")?;
    if sequence.len() > MAXIMUM_ELEMENTS_PER_CARD {
        return Err(invalid(
            &format!("{card_path}.elements"),
            format!("une carte ne peut pas contenir plus de {MAXIMUM_ELEMENTS_PER_CARD} éléments"),
            elements_node,
            "ELEMENT_COUNT_INVALID",
        ));
    }
    let mut elements = Vec::with_capacity(sequence.len());
    let mut ids = HashSet::new();
    for (index, node) in sequence.iter().enumerate() {
        let path = format!("{card_path}.elements[{index}]");
        let mapping = require_mapping(node, &path)?;
        let kind = read_required_string(required(node, mapping, "kind", &path, "YAML_FIELD_MISSING")?, &format!("{path}.kind"))?;
        let id = normalize_id(
            &read_required_string(required(node, mapping, "id", &path, "YAML_FIELD_MISSING")?, &format!("{path}.id"))?,
            &format!("{path}.id"),
            node,
            "IDENTIFIER_INVALID",
        )?;
        if !ids.insert(id.clone()) {
            return Err(invalid(
                &format!("{path}.id"),
                "identifiant d’élément dupliqué sans distinction de casse",
                node,
                "IDENTIFIER_DUPLICATE",
            ));
        }
        let section_text =
            read_required_string(required(node, mapping, "section", &path, "YAML_FIELD_MISSING")?, &format!("{path}.section"))?;
        let section = match section_text.as_str() {
            "question" => SECTION_QUESTION,
            "answer" => SECTION_ANSWER,
            _ => {
                return Err(invalid(
                    &format!("{path}.section"),
                    "la valeur doit être question ou answer",
                    node,
                    "ELEMENT_SECTION_INVALID",
                ));
            }
        };
        let control_section = || -> DeckResult<()> {
            if section == SECTION_QUESTION {
                Ok(())
            } else {
                Err(invalid(
                    &format!("{path}.section"),
                    "un contrôle doit être rattaché à question",
                    node,
                    "ELEMENT_SECTION_INVALID",
                ))
            }
        };
        match kind.as_str() {
            "image" => {
                ensure_known_properties(node, &["id", "kind", "section", "asset", "alt"], &path)?;
                let asset = read_required_string(required(node, mapping, "asset", &path, "YAML_FIELD_MISSING")?, &format!("{path}.asset"))?;
                let alt = optional_string(mapping, "alt", &path)?;
                let image_data = read_image(image_root, &asset, &format!("{path}.asset"), node)?;
                *total_image_bytes += image_data.len() as u64;
                if *total_image_bytes > MAXIMUM_TOTAL_IMAGE_BYTES {
                    return Err(invalid(&path, "les images cumulées dépassent 50 Mio", node, "IMAGE_TOTAL_SIZE_EXCEEDED"));
                }
                elements.push(DeckElement::Image(DeckImage { id, kind: KIND_IMAGE, section, asset_name: asset, alt, image_data }));
            }
            "checkbox" => {
                ensure_known_properties(node, &["id", "kind", "section", "label", "expected"], &path)?;
                control_section()?;
                let label = read_non_empty_string(
                    required(node, mapping, "label", &path, "YAML_FIELD_MISSING")?,
                    &format!("{path}.label"),
                    "YAML_VALUE_EMPTY",
                )?;
                let expected = optional_boolean(mapping, "expected", &path)?;
                elements.push(DeckElement::Checkbox(DeckCheckbox { id, kind: KIND_CHECKBOX, section: SECTION_QUESTION, label, expected }));
            }
            "radio" | "select" => {
                let allowed: &[&str] = if kind == "radio" {
                    &["id", "kind", "section", "label", "options", "expected", "layout"]
                } else {
                    &["id", "kind", "section", "label", "options", "expected"]
                };
                ensure_known_properties(node, allowed, &path)?;
                let layout = match optional_string(mapping, "layout", &path)?.as_deref() {
                    None | Some("stacked") => LAYOUT_STACKED,
                    Some("inline") => LAYOUT_INLINE,
                    Some(_) => {
                        return Err(invalid(&format!("{path}.layout"), "la valeur doit être stacked ou inline", node, "ELEMENT_INVALID"));
                    }
                };
                control_section()?;
                let label = optional_string(mapping, "label", &path)?.filter(|label| !label.trim().is_empty());
                let options_node = required(node, mapping, "options", &path, "YAML_FIELD_MISSING")?;
                let options_sequence = require_sequence(options_node, &format!("{path}.options"), "YAML_STRUCTURE_INVALID")?;
                if !(2..=MAXIMUM_OPTIONS_PER_CONTROL).contains(&options_sequence.len()) {
                    return Err(invalid(
                        &format!("{path}.options"),
                        format!("un contrôle doit contenir de 2 à {MAXIMUM_OPTIONS_PER_CONTROL} options"),
                        options_node,
                        "OPTION_COUNT_INVALID",
                    ));
                }
                let options = read_options(options_sequence, &path)?;
                let expected = optional_id(mapping, "expected", &path)?;
                if let Some(expected) = &expected {
                    if !options.iter().any(|option| &option.id == expected) {
                        return Err(invalid(&format!("{path}.expected"), "l’option attendue n’existe pas", node, "EXPECTED_OPTION_UNKNOWN"));
                    }
                }
                elements.push(DeckElement::Choice(DeckChoice {
                    id,
                    kind: if kind == "radio" { KIND_RADIO } else { KIND_SELECT },
                    section: SECTION_QUESTION,
                    label,
                    options,
                    expected,
                    layout,
                }));
            }
            _ => {
                return Err(invalid(&format!("{path}.kind"), "type d’élément inconnu", node, "ELEMENT_KIND_UNSUPPORTED"));
            }
        }
    }
    Ok(elements)
}

fn read_options(sequence: &[Node], element_path: &str) -> DeckResult<Vec<DeckOption>> {
    let mut result = Vec::with_capacity(sequence.len());
    let mut ids = HashSet::new();
    for (index, node) in sequence.iter().enumerate() {
        let path = format!("{element_path}.options[{index}]");
        let mapping = require_mapping(node, &path)?;
        ensure_known_properties(node, &["id", "label"], &path)?;
        let id = normalize_id(
            &read_required_string(required(node, mapping, "id", &path, "YAML_FIELD_MISSING")?, &format!("{path}.id"))?,
            &format!("{path}.id"),
            node,
            "IDENTIFIER_INVALID",
        )?;
        if !ids.insert(id.clone()) {
            return Err(invalid(
                &format!("{path}.id"),
                "identifiant d’option dupliqué sans distinction de casse",
                node,
                "IDENTIFIER_DUPLICATE",
            ));
        }
        let label = read_non_empty_string(
            required(node, mapping, "label", &path, "OPTION_LABEL_INVALID")?,
            &format!("{path}.label"),
            "OPTION_LABEL_INVALID",
        )?;
        result.push(DeckOption { id, label });
    }
    Ok(result)
}

fn read_tags(card: &[(Node, Node)], path: &str) -> DeckResult<Vec<String>> {
    let Some(tags_node) = try_get(card, "tags") else {
        return Ok(Vec::new());
    };
    let sequence = require_sequence(tags_node, &format!("{path}.tags"), "TAG_INVALID")?;
    if sequence.len() > MAXIMUM_TAGS_PER_CARD {
        return Err(invalid(
            &format!("{path}.tags"),
            format!("au plus {MAXIMUM_TAGS_PER_CARD} tags sont autorisés"),
            tags_node,
            "TAG_INVALID",
        ));
    }
    let mut tags = Vec::with_capacity(sequence.len());
    let mut unique = HashSet::new();
    for (index, node) in sequence.iter().enumerate() {
        let tag_path = format!("{path}.tags[{index}]");
        let tag = read_non_empty_string(node, &tag_path, "TAG_INVALID")?.trim().to_owned();
        if count_characters(&tag) > 64 {
            return Err(invalid(&tag_path, "un tag ne peut pas dépasser 64 caractères", node, "TAG_INVALID"));
        }
        if unique.insert(tag.to_lowercase()) {
            tags.push(tag);
        }
    }
    Ok(tags)
}

#[allow(clippy::too_many_arguments)]
fn validate_card_content(
    path: &str,
    question: Option<String>,
    answer: Option<String>,
    instructions: Option<&str>,
    elements: &[DeckElement],
    source: &Node,
    validate_business: bool,
) -> DeckResult<(Option<String>, Option<String>)> {
    let elements_by_id: HashMap<&str, &DeckElement> = elements.iter().map(|element| (element.id(), element)).collect();
    let mut referenced = HashSet::new();
    let question = normalize_references(
        question.as_deref(),
        &format!("{path}.question"),
        SECTION_QUESTION,
        &elements_by_id,
        &mut referenced,
        source,
    )?;
    let answer = normalize_references(
        answer.as_deref(),
        &format!("{path}.answer"),
        SECTION_ANSWER,
        &elements_by_id,
        &mut referenced,
        source,
    )?;
    if let Some(instructions) = instructions {
        let instructions_path = format!("{path}.instructions");
        if read_markdown(instructions, &instructions_path, source)?
            .iter()
            .any(|token| token.kind == MarkdownKind::Reference)
        {
            return Err(invalid(
                &instructions_path,
                "les consignes ne peuvent pas insérer d’éléments",
                source,
                "INSTRUCTIONS_REFERENCE_FORBIDDEN",
            ));
        }
    }
    let explicit_question = markdown::has_visible_text(question.as_deref())?
        || elements.iter().any(|element| element.section() == SECTION_QUESTION);
    if validate_business && !explicit_question {
        return Err(invalid(&format!("{path}.question"), "la question composée est vide", source, "QUESTION_EMPTY"));
    }
    let explicit_answer = markdown::has_visible_text(answer.as_deref())?
        || elements.iter().any(|element| matches!(element, DeckElement::Image(image) if image.section == SECTION_ANSWER));
    let controls: Vec<_> = elements.iter().filter(|element| !matches!(element, DeckElement::Image(_))).collect();
    let can_be_generated = !controls.is_empty()
        && controls.iter().all(|element| match element {
            DeckElement::Checkbox(checkbox) => checkbox.expected.is_some(),
            DeckElement::Choice(control) => control.expected.is_some(),
            DeckElement::Image(_) => true,
        });
    if validate_business && !explicit_answer && !can_be_generated {
        return Err(invalid(
            &format!("{path}.answer"),
            "la réponse composée est vide et ne peut pas être générée",
            source,
            "ANSWER_UNAVAILABLE",
        ));
    }
    Ok((question, answer))
}

fn normalize_references(
    content: Option<&str>,
    path: &str,
    section: u8,
    elements: &HashMap<&str, &DeckElement>,
    referenced: &mut HashSet<String>,
    source: &Node,
) -> DeckResult<Option<String>> {
    let Some(content) = content else {
        return Ok(None);
    };
    let characters: Vec<char> = content.chars().collect();
    let mut result = String::with_capacity(content.len());
    let mut offset = 0;
    for token in read_markdown(content, path, source)?
        .into_iter()
        .filter(|token| token.kind == MarkdownKind::Reference)
    {
        let id = normalize_id(&token.value, path, source, "MARKDOWN_REFERENCE_MALFORMED")?;
        let Some(element) = elements.get(id.as_str()) else {
            return Err(invalid(
                path,
                format!("la référence « {} » ne correspond à aucun élément", token.value),
                source,
                "REFERENCE_UNKNOWN",
            ));
        };
        if element.section() != section {
            return Err(invalid(
                path,
                format!("la référence « {} » est dans la mauvaise section", token.value),
                source,
                "REFERENCE_SECTION_MISMATCH",
            ));
        }
        if !referenced.insert(id.clone()) {
            return Err(invalid(
                path,
                format!("l’élément « {} » est référencé plusieurs fois", token.value),
                source,
                "REFERENCE_DUPLICATE",
            ));
        }
        result.extend(&characters[offset..token.start]);
        result.push_str("{{");
        result.push_str(&id);
        result.push_str("}}");
        offset = token.start + token.length;
    }
    result.extend(&characters[offset..]);
    Ok(Some(result))
}

fn read_markdown(content: &str, path: &str, source: &Node) -> DeckResult<Vec<MarkdownToken>> {
    markdown::parse(Some(content))
        .map_err(|error| invalid(path, error.message, source, "MARKDOWN_REFERENCE_MALFORMED"))
}

fn is_reparse_point(path: &Path) -> bool {
    let Ok(metadata) = std::fs::symlink_metadata(path) else {
        return false;
    };
    #[cfg(windows)]
    {
        use std::os::windows::fs::MetadataExt;
        metadata.file_attributes() & 0x400 != 0
    }
    #[cfg(not(windows))]
    {
        metadata.file_type().is_symlink()
    }
}

/// A link directly under the filesystem root (macOS `/var`, `/tmp`, `/etc` → `/private/…`, Linux
/// `/bin`, `/lib` → `/usr/…`). Only an administrator can create one, so it cannot come from an
/// imported deck; v1 only runs on Windows, where this case does not exist.
fn is_system_root_link(path: &Path) -> bool {
    !cfg!(windows) && path.parent() == Some(Path::new("/"))
}

/// Port of `LocalFilePaths.RejectLinks`.
pub(crate) fn reject_links(path: &Path) -> DeckResult<()> {
    let full = std::path::absolute(path).unwrap_or_else(|_| path.to_path_buf());
    let mut current = Some(full.as_path());
    while let Some(candidate) = current {
        if is_reparse_point(candidate) && !is_system_root_link(candidate) {
            return Err(DeckError::invalid(
                "IMAGE_LINK_FORBIDDEN",
                format!("Les liens symboliques et jonctions sont interdits : {}", candidate.display()),
                None,
            ));
        }
        current = candidate.parent();
    }
    Ok(())
}

fn read_image(image_root: &Path, asset: &str, path: &str, source: &Node) -> DeckResult<Vec<u8>> {
    let lower = asset.to_lowercase();
    if asset.trim().is_empty()
        || lower.starts_with("http:")
        || lower.starts_with("https:")
        || asset.starts_with('/')
        || asset.starts_with('\\')
        || asset.contains(':')
    {
        return Err(invalid(path, "l’image doit être un chemin relatif local", source, "IMAGE_PATH_INVALID"));
    }
    let normalized = asset.replace('\\', "/");
    let segments: Vec<&str> = normalized.split('/').collect();
    if segments.iter().any(|segment| matches!(*segment, "" | "." | "..")) {
        return Err(invalid(
            path,
            "le chemin d’image doit rester dans le dossier autorisé",
            source,
            if segments.contains(&"..") { "IMAGE_PATH_OUTSIDE_ROOT" } else { "IMAGE_PATH_INVALID" },
        ));
    }
    let mut current = image_root.to_path_buf();
    for (index, segment) in segments.iter().enumerate() {
        current.push(segment);
        let exists = if index == segments.len() - 1 { current.is_file() } else { current.is_dir() };
        if !exists {
            return Err(invalid(path, "le fichier image est introuvable", source, "IMAGE_NOT_FOUND"));
        }
        if is_reparse_point(&current) {
            return Err(invalid(path, "les liens symboliques dans le chemin d’image sont interdits", source, "IMAGE_LINK_FORBIDDEN"));
        }
    }
    let file_name = segments[segments.len() - 1];
    let extension = file_name.rfind('.').map(|index| file_name[index..].to_ascii_lowercase()).unwrap_or_default();
    if !matches!(extension.as_str(), ".png" | ".jpg" | ".jpeg") {
        return Err(invalid(path, "seuls les formats PNG et JPEG sont pris en charge", source, "IMAGE_FORMAT_UNSUPPORTED"));
    }
    let length = std::fs::metadata(&current).map(|metadata| metadata.len()).unwrap_or(0);
    if !(1..=MAXIMUM_IMAGE_BYTES as u64).contains(&length) {
        return Err(invalid(path, "une image est limitée à 4 Mio", source, "IMAGE_SIZE_INVALID"));
    }
    let data = read_all_bytes(&current, MAXIMUM_IMAGE_BYTES, "IMAGE_SIZE_INVALID")?;
    if let Some((code, message)) = image_validation_error(&data) {
        return Err(invalid(path, message, source, code));
    }
    Ok(data)
}

/// Port of `LocalFilePaths.ReadAllBytes`.
pub(crate) fn read_all_bytes(path: &Path, maximum_bytes: usize, size_code: &str) -> DeckResult<Vec<u8>> {
    reject_links(path)?;
    let failed = |error: std::io::Error| DeckError::invalid("INPUT_READ_FAILED", error.to_string(), None);
    let length = std::fs::metadata(path).map_err(failed)?.len();
    if length > maximum_bytes as u64 {
        return Err(DeckError::invalid(
            size_code,
            format!("Le fichier « {} » dépasse {maximum_bytes} octets.", path.display()),
            None,
        ));
    }
    let bytes = std::fs::read(path).map_err(failed)?;
    if bytes.len() as u64 != length {
        return Err(DeckError::invalid(
            "INPUT_READ_FAILED",
            format!("Le fichier « {} » a changé pendant sa lecture.", path.display()),
            None,
        ));
    }
    Ok(bytes)
}

fn image_root(path: &Path) -> DeckResult<PathBuf> {
    let root = std::path::absolute(path).unwrap_or_else(|_| path.to_path_buf());
    if !root.is_dir() {
        return Err(DeckError::source("$.elements", None, "le dossier d’images est introuvable", "IMAGE_DIRECTORY_NOT_FOUND", None));
    }
    reject_links(&root)?;
    Ok(root)
}

fn read_uid(mapping: &[(Node, Node)], path: &str) -> DeckResult<String> {
    let uid_path = format!("{path}.uid");
    match try_get(mapping, "uid") {
        None => Ok(new_guid().to_uppercase()),
        Some(node) => normalize_id(&read_required_string(node, &uid_path)?, &uid_path, node, "UID_INVALID"),
    }
}

fn normalize_id(value: &str, path: &str, source: &Node, code: &str) -> DeckResult<String> {
    if !is_valid_identifier(value) {
        return Err(invalid(path, "l’identifiant doit commencer et finir par une lettre ASCII ou un chiffre", source, code));
    }
    Ok(value.to_ascii_uppercase())
}

fn ensure_known_properties(node: &Node, allowed: &[&str], path: &str) -> DeckResult<()> {
    let NodeKind::Mapping(children) = &node.kind else {
        return Ok(());
    };
    for (key, _) in children {
        let NodeKind::Scalar(name, _) = &key.kind else {
            return Err(structure(path, "les noms de propriétés doivent être des chaînes simples", key));
        };
        if !allowed.contains(&name.as_str()) {
            return Err(invalid(&format!("{path}.{name}"), "propriété inconnue", key, "YAML_FIELD_UNKNOWN"));
        }
    }
    Ok(())
}

fn required<'a>(owner: &Node, mapping: &'a [(Node, Node)], property: &str, path: &str, code: &str) -> DeckResult<&'a Node> {
    try_get(mapping, property).ok_or_else(|| {
        invalid(
            &format!("{path}.{property}"),
            "champ obligatoire absent",
            owner,
            if path == "$" && property == "title" { "DECK_TITLE_INVALID" } else { code },
        )
    })
}

fn try_get<'a>(mapping: &'a [(Node, Node)], property: &str) -> Option<&'a Node> {
    mapping.iter().find_map(|(key, value)| match &key.kind {
        NodeKind::Scalar(name, _) if name == property => Some(value),
        _ => None,
    })
}

fn require_mapping<'a>(node: &'a Node, path: &str) -> DeckResult<&'a [(Node, Node)]> {
    match &node.kind {
        NodeKind::Mapping(children) => Ok(children),
        _ => Err(structure(path, "un objet YAML est attendu", node)),
    }
}

fn require_sequence<'a>(node: &'a Node, path: &str, code: &str) -> DeckResult<&'a [Node]> {
    match &node.kind {
        NodeKind::Sequence(children) => Ok(children),
        _ => Err(invalid(path, "une liste YAML est attendue", node, code)),
    }
}

fn read_required_string(node: &Node, path: &str) -> DeckResult<String> {
    let NodeKind::Scalar(value, style) = &node.kind else {
        return Err(invalid(path, "une chaîne est attendue", node, "YAML_VALUE_TYPE_INVALID"));
    };
    if is_null(value, *style) {
        return Err(invalid(path, "une chaîne est attendue", node, "YAML_VALUE_TYPE_INVALID"));
    }
    if is_non_string_scalar(value, *style) {
        return Err(invalid(
            path,
            "une chaîne est attendue (utiliser des guillemets pour un nombre ou booléen)",
            node,
            "YAML_VALUE_TYPE_INVALID",
        ));
    }
    Ok(value.clone())
}

fn read_non_empty_string(node: &Node, path: &str, code: &str) -> DeckResult<String> {
    let value = read_required_string(node, path)?;
    if value.trim().is_empty() {
        return Err(invalid(path, "la chaîne ne peut pas être vide ou blanche", node, code));
    }
    validate_field_length(Some(&value), path, node)?;
    Ok(value)
}

fn optional_string(mapping: &[(Node, Node)], property: &str, path: &str) -> DeckResult<Option<String>> {
    let Some(node) = try_get(mapping, property) else {
        return Ok(None);
    };
    match &node.kind {
        NodeKind::Scalar(value, style) if is_null(value, *style) => Ok(None),
        NodeKind::Scalar(..) => read_required_string(node, &format!("{path}.{property}")).map(Some),
        _ => Err(invalid(&format!("{path}.{property}"), "une chaîne est attendue", node, "YAML_VALUE_TYPE_INVALID")),
    }
}

fn optional_boolean(mapping: &[(Node, Node)], property: &str, path: &str) -> DeckResult<Option<bool>> {
    let Some(node) = try_get(mapping, property) else {
        return Ok(None);
    };
    match &node.kind {
        NodeKind::Scalar(value, TScalarStyle::Plain) if value == "true" => Ok(Some(true)),
        NodeKind::Scalar(value, TScalarStyle::Plain) if value == "false" => Ok(Some(false)),
        _ => Err(invalid(
            &format!("{path}.{property}"),
            "une valeur booléenne true ou false est attendue",
            node,
            "YAML_VALUE_TYPE_INVALID",
        )),
    }
}

fn optional_id(mapping: &[(Node, Node)], property: &str, path: &str) -> DeckResult<Option<String>> {
    let Some(node) = try_get(mapping, property) else {
        return Ok(None);
    };
    let property_path = format!("{path}.{property}");
    normalize_id(&read_required_string(node, &property_path)?, &property_path, node, "EXPECTED_OPTION_UNKNOWN").map(Some)
}

fn read_integer(node: &Node, path: &str) -> DeckResult<i32> {
    if let NodeKind::Scalar(text, TScalarStyle::Plain) = &node.kind {
        if !text.is_empty() && text.bytes().all(|byte| byte.is_ascii_digit()) {
            if let Ok(value) = text.parse::<i32>() {
                return Ok(value);
            }
        }
    }
    Err(invalid(path, "un entier YAML est attendu", node, "YAML_VALUE_TYPE_INVALID"))
}

fn is_null(value: &str, style: TScalarStyle) -> bool {
    style == TScalarStyle::Plain && (value.is_empty() || value == "~" || value.eq_ignore_ascii_case("null"))
}

/// `bool.TryParse` or invariant `double.TryParse(NumberStyles.Float)` on a plain scalar.
pub(crate) fn is_non_string_scalar(value: &str, style: TScalarStyle) -> bool {
    if style != TScalarStyle::Plain {
        return false;
    }
    let trimmed = value.trim();
    if trimmed.eq_ignore_ascii_case("true") || trimmed.eq_ignore_ascii_case("false") {
        return true;
    }
    let unsigned = trimmed.strip_prefix(['+', '-']).unwrap_or(trimmed);
    if unsigned.eq_ignore_ascii_case("infinity") || unsigned.eq_ignore_ascii_case("nan") || unsigned == "∞" {
        return true;
    }
    let bytes = unsigned.as_bytes();
    let mut index = 0;
    let integer_start = index;
    while index < bytes.len() && bytes[index].is_ascii_digit() {
        index += 1;
    }
    let mut digits = index - integer_start;
    if index < bytes.len() && bytes[index] == b'.' {
        index += 1;
        let fraction_start = index;
        while index < bytes.len() && bytes[index].is_ascii_digit() {
            index += 1;
        }
        digits += index - fraction_start;
    }
    if digits == 0 {
        return false;
    }
    if index < bytes.len() && (bytes[index] == b'e' || bytes[index] == b'E') {
        index += 1;
        if index < bytes.len() && (bytes[index] == b'+' || bytes[index] == b'-') {
            index += 1;
        }
        let exponent_start = index;
        while index < bytes.len() && bytes[index].is_ascii_digit() {
            index += 1;
        }
        if index == exponent_start {
            return false;
        }
    }
    index == bytes.len()
}

fn validate_field_length(value: Option<&str>, path: &str, source: &Node) -> DeckResult<()> {
    if value.is_some_and(|value| count_characters(value) > MAXIMUM_FIELD_CHARACTERS) {
        return Err(invalid(
            path,
            format!("un champ ne peut pas dépasser {MAXIMUM_FIELD_CHARACTERS} caractères"),
            source,
            "FIELD_TOO_LONG",
        ));
    }
    Ok(())
}

/// Port of `AddSourceContext`: points the diagnostic at the node designated by the error path.
fn add_source_context(mut error: DeckError, root: &Node) -> DeckError {
    let path = error.source_path.clone().unwrap_or_default();
    let mut node = root;
    let mut card = None;
    let mut rest = path.strip_prefix('$').unwrap_or(&path);
    while !rest.is_empty() {
        if let Some(after) = rest.strip_prefix('.') {
            let end = after.find(['.', '[']).unwrap_or(after.len());
            let name = &after[..end];
            match &node.kind {
                NodeKind::Mapping(children) if !name.is_empty() => match try_get(children, name) {
                    Some(value) => node = value,
                    None => break,
                },
                _ => break,
            }
            rest = &after[end..];
        } else if let Some(after) = rest.strip_prefix('[') {
            let Some(end) = after.find(']') else { break };
            let Ok(index) = after[..end].parse::<usize>() else { break };
            match &node.kind {
                NodeKind::Sequence(children) if index < children.len() => {
                    node = &children[index];
                    if card.is_none() && path.starts_with("$.cards[") {
                        let uid = match &node.kind {
                            NodeKind::Mapping(children) => try_get(children, "uid").and_then(|uid| match &uid.kind {
                                NodeKind::Scalar(value, _) if is_valid_identifier(value) => Some(value.to_ascii_uppercase()),
                                _ => None,
                            }),
                            _ => None,
                        };
                        card = Some((index, uid));
                    }
                }
                _ => break,
            }
            rest = &after[end + 1..];
        } else {
            break;
        }
    }
    error.diagnostic.line = Some(node.line);
    error.diagnostic.column = Some(node.column);
    if let Some((index, uid)) = card {
        error = error.with_card(index, uid);
    }
    error
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;
    use crate::transfer::bdeck;
    use crate::transfer::tests::{PNG, temporary_directory};
    use crate::transfer::yaml_writer;

    #[test]
    fn only_system_root_links_are_tolerated() {
        assert!(!is_system_root_link(Path::new("/")));
        assert!(!is_system_root_link(Path::new("/home/user/decks")));
        assert_eq!(is_system_root_link(Path::new("/var")), !cfg!(windows));
    }

    /// macOS keeps temporary files under `/var` (a link to `/private/var`): they must import,
    /// while a link created inside the user's folders is still refused.
    #[cfg(unix)]
    #[test]
    fn user_links_are_refused_but_system_temp_folder_is_accepted() {
        let directory = temporary_directory("links");
        let file = directory.join("deck.yaml");
        std::fs::write(&file, "x").unwrap();
        assert!(reject_links(&file).is_ok());
        let link = directory.join("link");
        std::os::unix::fs::symlink(&directory, &link).unwrap();
        let error = reject_links(&link.join("deck.yaml")).unwrap_err();
        assert_eq!(error.diagnostic.code, "IMAGE_LINK_FORBIDDEN");
    }

    pub(crate) struct Fixture {
        pub(crate) directory: PathBuf,
    }

    impl Fixture {
        pub(crate) fn new() -> Self {
            Self { directory: temporary_directory("parser") }
        }

        pub(crate) fn parse(&self, yaml: &str) -> DeckResult<DeckV2> {
            parse(yaml.as_bytes(), &self.directory, true)
        }

        fn parse_lenient(&self, yaml: &str) -> DeckResult<DeckV2> {
            parse(yaml.as_bytes(), &self.directory, false)
        }
    }

    impl Drop for Fixture {
        fn drop(&mut self) {
            let _ = std::fs::remove_dir_all(&self.directory);
        }
    }

    fn choice(deck: &DeckV2) -> &DeckChoice {
        match &deck.cards[0].elements[0] {
            DeckElement::Choice(choice) => choice,
            other => panic!("{other:?}"),
        }
    }

    #[test]
    fn radio_layout_survives_compilation_and_decompilation() {
        let fixture = Fixture::new();
        for layout in ["", "layout: stacked", "layout: inline"] {
            let deck = fixture
                .parse(&format!(
                    "schemaVersion: 2\ntitle: Deck\ncards:\n  - question: Q\n    elements:\n      - id: choice\n        kind: radio\n        section: question\n        {layout}\n        expected: a\n        options:\n          - {{ id: a, label: First }}\n          - {{ id: b, label: Second }}\n"
                ))
                .unwrap();
            let expected = if layout == "layout: inline" { LAYOUT_INLINE } else { LAYOUT_STACKED };
            assert_eq!(choice(&deck).layout, expected);
            let compiled = bdeck::read(&bdeck::write(&deck, true).unwrap()).unwrap();
            assert_eq!(choice(&compiled).layout, expected);
            let yaml = yaml_writer::write(&compiled).unwrap();
            assert!(String::from_utf8(yaml.clone()).unwrap().contains(if expected == LAYOUT_INLINE {
                "layout: inline"
            } else {
                "layout: stacked"
            }));
            assert_eq!(choice(&parse(&yaml, &fixture.directory, true).unwrap()).layout, expected);
        }
    }

    #[test]
    fn rejects_invalid_or_inapplicable_radio_layouts() {
        let fixture = Fixture::new();
        for (kind, layout) in [("radio", "horizontal"), ("radio", "Inline"), ("select", "inline"), ("select", "stacked"), ("checkbox", "inline")] {
            let yaml = format!(
                "schemaVersion: 2\ntitle: Deck\ncards:\n  - question: Q\n    answer: A\n    elements:\n      - id: choice\n        kind: {kind}\n        section: question\n        label: Choice\n        layout: {layout}\n        options:\n          - {{ id: a, label: First }}\n          - {{ id: b, label: Second }}\n"
            );
            assert!(fixture.parse(&yaml).is_err());
            assert!(fixture.parse_lenient(&yaml).is_err());
        }
    }

    #[test]
    fn normalizes_string_uids_and_preserves_distinct_numeric_strings() {
        let fixture = Fixture::new();
        let deck = fixture
            .parse("schemaVersion: 2\nuid: \"deck-az_104\"\ntitle: Deck\ncards:\n  - uid: \"1\"\n    question: Q\n    answer: A\n  - uid: \"01\"\n    question: Q\n    answer: A\n  - uid: \"cArd_2\"\n    question: Q\n    answer: A\n")
            .unwrap();
        assert_eq!(deck.uid, "DECK-AZ_104");
        assert_eq!(deck.cards.iter().map(|card| card.uid.as_str()).collect::<Vec<_>>(), vec!["1", "01", "CARD_2"]);
        let compiled = bdeck::read(&bdeck::write(&deck, true).unwrap()).unwrap();
        let restored = parse(&yaml_writer::write(&compiled).unwrap(), &fixture.directory, true).unwrap();
        assert_eq!(restored, deck);
    }

    #[test]
    fn rejects_invalid_or_non_string_uids_at_either_scope() {
        let fixture = Fixture::new();
        for value in ["1", "01", "true", "null", "\"\"", "\"_bad\"", "\"bad-\"", "\"é\"", "\"a/b\"", "\"a b\""] {
            for deck_scope in [true, false] {
                let source = format!(
                    "schemaVersion: 2\ntitle: Deck\n{}cards:\n  - question: Q\n    answer: A\n{}",
                    if deck_scope { format!("uid: {value}\n") } else { String::new() },
                    if deck_scope { String::new() } else { format!("    uid: {value}\n") }
                );
                let error = fixture.parse_lenient(&source).unwrap_err();
                assert_eq!(
                    error.source_path.as_deref(),
                    Some(if deck_scope { "$.uid" } else { "$.cards[0].uid" }),
                    "{value} {deck_scope}"
                );
            }
        }
    }

    #[test]
    fn rejects_case_insensitive_card_uid_collisions() {
        let fixture = Fixture::new();
        let error = fixture
            .parse("schemaVersion: 2\nuid: \"deck\"\ntitle: Deck\ncards:\n  - uid: \"card-a\"\n    question: Q\n    answer: A\n  - uid: \"CARD-A\"\n    question: Q\n    answer: A\n")
            .unwrap_err();
        assert!(error.message.contains("dupliqué"));
    }

    #[test]
    fn skipping_business_validation_still_produces_canonical_ids_but_import_rejects_missing_content() {
        let fixture = Fixture::new();
        let source = "schemaVersion: 2\ntitle: Incomplete\ncards:\n  - elements:\n      - id: enabled\n        kind: checkbox\n        section: question\n        label: Enabled\n";
        assert!(fixture.parse(source).is_err());
        let deck = fixture.parse_lenient(source).unwrap();
        assert_eq!(deck.cards[0].elements[0].id(), "ENABLED");
        assert!(uuid::Uuid::parse_str(&deck.uid).is_ok());
        assert_eq!(deck.uid, deck.uid.to_uppercase());
        assert_eq!(deck.cards[0].uid, deck.cards[0].uid.to_uppercase());
        let compiled = bdeck::write(&deck, false).unwrap();
        assert!(bdeck::read(&compiled).is_err());
    }

    #[test]
    fn skipping_business_validation_never_bypasses_structure_or_reference_checks() {
        let fixture = Fixture::new();
        for fields in [
            "question: '{{unknown}}'",
            "question: !custom value",
            "question: 123",
            "question: true",
            "question: Q\n    answer: A\n    answer: B",
        ] {
            assert!(fixture.parse_lenient(&format!("schemaVersion: 2\ntitle: Invalid\ncards:\n  - {fields}")).is_err(), "{fields}");
        }
    }

    #[test]
    fn rejects_excessive_depth_before_building_the_yaml_graph() {
        let fixture = Fixture::new();
        let error = fixture.parse_lenient(&format!("{}x{}", "[".repeat(1000), "]".repeat(1000))).unwrap_err();
        assert!(error.message.contains("profondeur"));
    }

    #[test]
    fn normalizes_element_references_and_generates_answer_from_expected_controls() {
        let fixture = Fixture::new();
        let deck = fixture
            .parse("schemaVersion: 2\ntitle: Deck v2\nlanguage: fr\ncards:\n  - question: \"Le service adapté est {{storage}}.\"\n    elements:\n      - id: storage\n        kind: select\n        section: question\n        options:\n          - id: blob\n            label: Stockage Blob\n          - id: files\n            label: Azure Files\n        expected: blob\n")
            .unwrap();
        assert_eq!(deck.language.as_deref(), Some("fr"));
        assert_eq!(deck.cards[0].question.as_deref(), Some("Le service adapté est {{STORAGE}}."));
        assert_eq!(deck.cards[0].answer, None);
        assert_eq!(deck.cards[0].elements[0].id(), "STORAGE");
        let decoded = bdeck::read(&bdeck::write(&deck, true).unwrap()).unwrap();
        assert_eq!(decoded, deck);
    }

    #[test]
    fn controls_only_question_with_explicit_answer_is_valid() {
        let fixture = Fixture::new();
        let deck = fixture
            .parse("schemaVersion: 2\ntitle: Cases\ncards:\n  - answer: \"La première affirmation est correcte.\"\n    elements:\n      - id: first\n        kind: checkbox\n        section: question\n        label: \"Première affirmation\"\n        expected: true\n      - id: second\n        kind: checkbox\n        section: question\n        label: \"Deuxième affirmation\"\n")
            .unwrap();
        assert_eq!(deck.cards[0].question, None);
        assert_eq!(deck.cards[0].elements.len(), 2);
    }

    #[test]
    fn rejects_case_insensitive_duplicate_element_ids() {
        let fixture = Fixture::new();
        let error = fixture
            .parse("schemaVersion: 2\ntitle: Doublons\ncards:\n  - question: Q\n    answer: A\n    elements:\n      - id: storage\n        kind: checkbox\n        section: question\n        label: Stockage\n      - id: STORAGE\n        kind: checkbox\n        section: question\n        label: Stockage\n")
            .unwrap_err();
        assert!(error.message.contains("dupliqué"));
    }

    #[test]
    fn embeds_images_without_changing_their_bytes() {
        let fixture = Fixture::new();
        std::fs::write(fixture.directory.join("diagram.png"), PNG).unwrap();
        let deck = fixture
            .parse("schemaVersion: 2\ntitle: Deck avec image\ncards:\n  - question: \"{{diagram}}\"\n    answer: \"Image affichée.\"\n    elements:\n      - id: diagram\n        kind: image\n        section: question\n        asset: diagram.png\n")
            .unwrap();
        let compiled = bdeck::read(&bdeck::write(&deck, true).unwrap()).unwrap();
        match &compiled.cards[0].elements[0] {
            DeckElement::Image(image) => assert_eq!(image.image_data, PNG),
            other => panic!("{other:?}"),
        }
        let outside = fixture
            .parse("schemaVersion: 2\ntitle: D\ncards:\n  - question: Q\n    answer: A\n    elements:\n      - id: i\n        kind: image\n        section: answer\n        asset: ../x.png\n")
            .unwrap_err();
        assert_eq!(outside.code(), "IMAGE_PATH_OUTSIDE_ROOT");
    }

    #[test]
    fn rejects_unknown_references_aliases_and_explicit_tags() {
        let fixture = Fixture::new();
        let unknown = fixture.parse("schemaVersion: 2\ntitle: Référence\ncards:\n  - question: \"{{missing}}\"\n    answer: A\n").unwrap_err();
        assert!(unknown.message.contains("ne correspond à aucun élément"));
        let alias = fixture
            .parse("schemaVersion: 2\ntitle: Alias\ndefaults: &defaults\n  question: Q\n  answer: A\ncards:\n  - *defaults\n")
            .unwrap_err();
        assert!(alias.message.contains("alias YAML"));
        let tag = fixture.parse("schemaVersion: 2\ntitle: !custom Deck\ncards:\n  - question: Q\n    answer: A\n").unwrap_err();
        assert!(tag.message.contains("tags YAML explicites"));
    }

    #[test]
    fn code_and_escaped_references_remain_literal_through_compiled_round_trip() {
        let fixture = Fixture::new();
        let deck = fixture
            .parse("schemaVersion: 2\ntitle: Literal\ncards:\n  - instructions: '`{{unknown}}` \\{{example}}'\n    question: '`` `tick` {{choice}} {{unknown}} **plain** `` \\{{choice}} {{choice}}'\n    answer: '`** **`'\n    elements:\n      - id: choice\n        kind: checkbox\n        section: question\n        label: Choice\n        expected: true\n")
            .unwrap();
        let expected = r"`` `tick` {{choice}} {{unknown}} **plain** `` \{{choice}} {{CHOICE}}";
        assert_eq!(deck.cards[0].question.as_deref(), Some(expected));
        let compiled = bdeck::read(&bdeck::write(&deck, true).unwrap()).unwrap();
        assert_eq!(compiled.cards[0].question.as_deref(), Some(expected));
        assert_eq!(compiled.cards[0].instructions, deck.cards[0].instructions);
        assert_eq!(compiled.cards[0].answer.as_deref(), Some("`** **`"));
    }

    #[test]
    fn still_rejects_real_references_outside_code() {
        let fixture = Fixture::new();
        for question in [r"\\{{missing}}", "`literal` {{missing}}", "`line\n{{missing}}`"] {
            let yaml = format!(
                "schemaVersion: 2\ntitle: Invalid\ncards:\n  - question: {}\n    answer: A",
                serde_json::to_string(question).unwrap()
            );
            assert!(fixture.parse(&yaml).is_err(), "{question}");
        }
    }

    #[test]
    fn rejects_answer_without_explicit_content_or_complete_expected_values() {
        let fixture = Fixture::new();
        let error = fixture
            .parse("schemaVersion: 2\ntitle: Réponse manquante\ncards:\n  - question: Q\n    elements:\n      - id: choice\n        kind: radio\n        section: question\n        options:\n          - id: a\n            label: A\n          - id: b\n            label: B\n")
            .unwrap_err();
        assert!(error.message.contains("$.cards[0].answer"));
    }

    #[test]
    fn attaches_stable_codes_and_one_based_source_positions() {
        let fixture = Fixture::new();
        let error = fixture.parse("schemaVersion: 3").unwrap_err();
        assert_eq!(error.code(), "SCHEMA_VERSION_UNSUPPORTED");
        assert_eq!(error.diagnostic.path.as_deref(), Some("$.schemaVersion"));
        assert_eq!(error.diagnostic.line, Some(1));
        assert_eq!(error.diagnostic.column, Some(16));

        let error = fixture.parse("schemaVersion: 2\ntitle: T\ncards:\n  - uid: x1\n    question: Q\n    answer: A\n    bogus: 1\n").unwrap_err();
        assert_eq!(error.code(), "YAML_FIELD_UNKNOWN");
        assert_eq!(error.diagnostic.card.as_ref().map(|card| (card.index, card.uid.clone())), Some((0, Some("X1".into()))));
    }
}
