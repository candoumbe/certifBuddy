//! Port of `PackageImportFileReader`: reads a compiled `.bdeck` chosen by the user.

use std::io::Read;
use std::path::Path;

use super::MAXIMUM_COMPILED_SIZE_BYTES;
use super::bdeck;
use super::imported_package::ImportedPackage;
use crate::core::text::{format, text};

/// `Path.GetExtension`: the last extension of the file name, dot included.
fn extension(path: &Path) -> String {
    let name = path.file_name().map(|name| name.to_string_lossy().into_owned()).unwrap_or_default();
    name.rfind('.').map(|index| name[index..].to_owned()).unwrap_or_default()
}

fn file_too_large(language: &str) -> String {
    format("ParserFileTooLarge", language, &[&(MAXIMUM_COMPILED_SIZE_BYTES / 1024 / 1024)])
}

/// Reads a package file; the error is the `PackageImportException` message.
pub fn read_package_file(path: &Path, language: &str) -> Result<ImportedPackage, String> {
    let language = if language == "en" { "en" } else { "fr" };
    if !extension(path).eq_ignore_ascii_case(".bdeck") {
        return Err(text("DeckCompiledOnly", language));
    }
    let unreadable = |_| format("ParserFileUnreadable", language, &[&path.display()]);
    let file = std::fs::File::open(path).map_err(unreadable)?;
    if file.metadata().map_err(unreadable)?.len() > MAXIMUM_COMPILED_SIZE_BYTES as u64 {
        return Err(file_too_large(language));
    }
    let mut bytes = Vec::new();
    file.take(MAXIMUM_COMPILED_SIZE_BYTES as u64 + 1).read_to_end(&mut bytes).map_err(unreadable)?;
    if bytes.len() > MAXIMUM_COMPILED_SIZE_BYTES {
        return Err(file_too_large(language));
    }
    bdeck::read(&bytes)
        .and_then(|deck| ImportedPackage::from_deck_v2(&deck))
        .map_err(|error| format("DeckFileInvalid", language, &[&error.message]))
}

/// The part of `UiText.TranslateImportError` reachable from `.bdeck` reading errors.
pub fn translate_import_error(message: &str, language: &str) -> String {
    if language != "en" {
        return message.to_owned();
    }
    if let Some(size) = message
        .strip_prefix("Le fichier dépasse la limite de ")
        .and_then(|rest| rest.strip_suffix(" Mio."))
        .filter(|size| !size.is_empty() && size.bytes().all(|byte| byte.is_ascii_digit()))
    {
        return format("ParserFileTooLarge", language, &[&size]);
    }
    if let Some(path) = message.strip_prefix("Le fichier « ").and_then(|rest| rest.strip_suffix(" » n’a pas pu être lu.")) {
        return format("ParserFileUnreadable", language, &[&path]);
    }
    message.to_owned()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::transfer::tests::{card, temporary_directory};
    use crate::transfer::{DeckV2, new_guid};

    #[test]
    fn reads_a_valid_file_without_changing_the_source() {
        let directory = temporary_directory("reader");
        let path = directory.join("package.bdeck");
        let source = bdeck::write(
            &DeckV2 { uid: new_guid(), title: "Source".into(), language: None, cards: vec![card(&new_guid(), "Q", "A")] },
            true,
        )
        .unwrap();
        std::fs::write(&path, &source).unwrap();
        let modified = std::fs::metadata(&path).unwrap().modified().unwrap();
        assert_eq!(read_package_file(&path, "fr").unwrap().title, "Source");
        assert_eq!(std::fs::read(&path).unwrap(), source);
        assert_eq!(std::fs::metadata(&path).unwrap().modified().unwrap(), modified);
        assert_eq!(std::fs::read_dir(&directory).unwrap().count(), 1);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn rejects_oversized_missing_and_non_compiled_files() {
        let directory = temporary_directory("reader");
        let oversized = directory.join("big.bdeck");
        std::fs::File::create(&oversized).unwrap().set_len(MAXIMUM_COMPILED_SIZE_BYTES as u64 + 1).unwrap();
        assert!(read_package_file(&oversized, "fr").unwrap_err().contains("50 Mio"));
        assert_eq!(std::fs::metadata(&oversized).unwrap().len(), MAXIMUM_COMPILED_SIZE_BYTES as u64 + 1);

        let missing = directory.join("missing.bdeck");
        assert!(read_package_file(&missing, "fr").unwrap_err().contains("n’a pas pu être lu"));
        assert_eq!(read_package_file(&missing, "en").unwrap_err(), format!("File “{}” could not be read.", missing.display()));

        for name in ["legacy.json", "disguised.bdeck"] {
            let path = directory.join(name);
            std::fs::write(&path, "{\"format\":\"certif-buddy\",\"schemaVersion\":1,\"title\":\"T\",\"cards\":[]}").unwrap();
            assert!(read_package_file(&path, "fr").is_err());
        }
        assert_eq!(read_package_file(&directory.join("legacy.json"), "fr").unwrap_err(), text("DeckCompiledOnly", "fr"));
        assert!(read_package_file(&directory.join("disguised.bdeck"), "fr").unwrap_err().starts_with("Le deck compilé est invalide : "));
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn translates_reader_errors_for_the_english_interface() {
        assert_eq!(translate_import_error("Le fichier dépasse la limite de 50 Mio.", "en"), "The file exceeds the 50 MiB limit.");
        assert_eq!(translate_import_error("Le fichier « x.bdeck » n’a pas pu être lu.", "en"), "File “x.bdeck” could not be read.");
        assert_eq!(translate_import_error("Autre", "en"), "Autre");
    }
}
