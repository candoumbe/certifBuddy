use std::collections::HashMap;
use std::sync::OnceLock;

use serde::Deserialize;

#[derive(Deserialize)]
struct Entry {
    fr: String,
    en: String,
}

#[derive(Deserialize)]
struct Catalog {
    texts: HashMap<String, Entry>,
    #[serde(rename = "avatarTexts")]
    avatar_texts: HashMap<String, HashMap<String, Entry>>,
}

fn catalog() -> &'static Catalog {
    static CATALOG: OnceLock<Catalog> = OnceLock::new();
    CATALOG.get_or_init(|| {
        serde_json::from_str(include_str!("../../../src/i18n/uiText.json"))
            .expect("the embedded UI text catalog is valid JSON")
    })
}

/// Returns a v1 UI text; unknown keys are a programming error, as in v1.
pub fn text(key: &str, language: &str) -> String {
    let entry = catalog()
        .texts
        .get(key)
        .unwrap_or_else(|| panic!("Unknown UI text: {key}."));
    if language == "en" {
        entry.en.clone()
    } else {
        entry.fr.clone()
    }
}

/// `UiText.Get(key, language, avatarPresetId)`: avatar-specific wording when one exists.
pub fn avatar_text(key: &str, language: &str, avatar_preset_id: &str) -> String {
    match catalog()
        .avatar_texts
        .get(avatar_preset_id)
        .and_then(|texts| texts.get(key))
    {
        Some(entry) if language == "en" => entry.en.clone(),
        Some(entry) => entry.fr.clone(),
        None => text(key, language),
    }
}

/// Replaces `{0}`, `{1}`… like `string.Format` for the simple placeholders used by v1.
pub fn format(key: &str, language: &str, arguments: &[&dyn std::fmt::Display]) -> String {
    let mut result = text(key, language);
    for (index, argument) in arguments.iter().enumerate() {
        result = result.replace(&format!("{{{index}}}"), &argument.to_string());
    }
    result
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reads_french_and_english_texts_with_placeholders() {
        assert_eq!(
            format("ParserChoiceCount", "fr", &[&2, &10]),
            "un QCM doit proposer entre 2 et 10 choix"
        );
        assert_ne!(
            text("ParserChoiceDuplicate", "en"),
            text("ParserChoiceDuplicate", "fr")
        );
        assert_eq!(
            text("ActivePackageStatus", "fr"),
            "Paquet actif pour les révisions : {0}"
        );
    }
}
