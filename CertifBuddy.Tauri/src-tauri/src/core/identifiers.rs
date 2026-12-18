use std::collections::HashSet;

const GRANDFATHERED: [&str; 26] = [
    "art-lojban",
    "cel-gaulish",
    "en-GB-oed",
    "i-ami",
    "i-bnn",
    "i-default",
    "i-enochian",
    "i-hak",
    "i-klingon",
    "i-lux",
    "i-mingo",
    "i-navajo",
    "i-pwn",
    "i-tao",
    "i-tay",
    "i-tsu",
    "no-bok",
    "no-nyn",
    "sgn-BE-FR",
    "sgn-BE-NL",
    "sgn-CH-DE",
    "zh-guoyu",
    "zh-hakka",
    "zh-min",
    "zh-min-nan",
    "zh-xiang",
];

fn alpha(value: &str, min: usize, max: usize) -> bool {
    (min..=max).contains(&value.len()) && value.bytes().all(|byte| byte.is_ascii_alphabetic())
}

fn alphanumeric(value: &str, min: usize, max: usize) -> bool {
    (min..=max).contains(&value.len()) && value.bytes().all(|byte| byte.is_ascii_alphanumeric())
}

/// Port of `LanguageTagValidator.IsValid` (BCP 47 well-formedness).
pub fn is_valid_language_tag(value: &str) -> bool {
    if GRANDFATHERED
        .iter()
        .any(|tag| tag.eq_ignore_ascii_case(value))
    {
        return true;
    }
    let subtags: Vec<&str> = value.split('-').collect();
    if subtags[0].eq_ignore_ascii_case("x") {
        return subtags.len() > 1 && subtags[1..].iter().all(|part| alphanumeric(part, 1, 8));
    }
    let mut index = 0;
    if alpha(subtags[0], 2, 3) {
        index += 1;
        let mut extlangs = 0;
        while index < subtags.len() && extlangs < 3 && alpha(subtags[index], 3, 3) {
            extlangs += 1;
            index += 1;
        }
    } else if alpha(subtags[0], 4, 4) || alpha(subtags[0], 5, 8) {
        index += 1;
    } else {
        return false;
    }
    if index < subtags.len() && alpha(subtags[index], 4, 4) {
        index += 1;
    }
    if index < subtags.len()
        && (alpha(subtags[index], 2, 2)
            || (subtags[index].len() == 3
                && subtags[index].bytes().all(|byte| byte.is_ascii_digit())))
    {
        index += 1;
    }
    while index < subtags.len()
        && (alphanumeric(subtags[index], 5, 8)
            || (subtags[index].len() == 4
                && subtags[index].as_bytes()[0].is_ascii_digit()
                && alphanumeric(subtags[index], 4, 4)))
    {
        index += 1;
    }
    let mut singletons = HashSet::new();
    while index < subtags.len()
        && subtags[index].len() == 1
        && !subtags[index].eq_ignore_ascii_case("x")
    {
        let singleton = subtags[index].as_bytes()[0].to_ascii_lowercase();
        if !singleton.is_ascii_alphanumeric() || !singletons.insert(singleton) {
            return false;
        }
        index += 1;
        let first = index;
        while index < subtags.len() && alphanumeric(subtags[index], 2, 8) {
            index += 1;
        }
        if index == first {
            return false;
        }
    }
    if index < subtags.len() && subtags[index].eq_ignore_ascii_case("x") {
        index += 1;
        let first = index;
        while index < subtags.len() && alphanumeric(subtags[index], 1, 8) {
            index += 1;
        }
        if index == first {
            return false;
        }
    }
    index == subtags.len()
}

/// Port of `DeckIdentifier.IsValid`.
pub fn is_valid_identifier(value: &str) -> bool {
    let bytes = value.as_bytes();
    !bytes.is_empty()
        && bytes[0].is_ascii_alphanumeric()
        && bytes[bytes.len() - 1].is_ascii_alphanumeric()
        && bytes
            .iter()
            .all(|byte| byte.is_ascii_alphanumeric() || *byte == b'_' || *byte == b'-')
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn language_tags_follow_bcp47_shapes() {
        for valid in [
            "fr",
            "fr-FR",
            "en-GB-oed",
            "zh-Hant-TW",
            "de-CH-1996",
            "x-private",
            "en-a-bbb-x-a",
        ] {
            assert!(is_valid_language_tag(valid), "{valid}");
        }
        for invalid in ["f", "fr_FR", "fr-", "en-a", "en-a-bb-a-cc", "x", "123"] {
            assert!(!is_valid_language_tag(invalid), "{invalid}");
        }
    }

    #[test]
    fn identifiers_allow_inner_dash_and_underscore_only() {
        assert!(is_valid_identifier("1244AC6D-5D71-47E7"));
        assert!(is_valid_identifier("a_b"));
        assert!(!is_valid_identifier("-a"));
        assert!(!is_valid_identifier("a-"));
        assert!(!is_valid_identifier("a b"));
        assert!(!is_valid_identifier(""));
    }
}
