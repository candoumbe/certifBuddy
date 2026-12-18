//! Port of `PackageLibrary`: the certification decks bundled with the application.

use std::path::Path;

use chrono::{DateTime, Utc};
use rusqlite::Connection;

use super::file_reader::read_package_file;
use super::imported_package::ImportedPackage;
use crate::storage::imports::{ImportError, create_package};

/// A bundled package; `id` is the file name without extension.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct LibraryPackage {
    pub id: String,
    pub package: ImportedPackage,
}

impl LibraryPackage {
    pub fn title(&self) -> &str {
        &self.package.title
    }

    pub fn card_count(&self) -> usize {
        self.package.cards.len()
    }
}

/// Error of `PackageLibrary.Load`: its exception message, and whether it is a
/// `PackageImportException` (translated by the library window).
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct LibraryLoadError {
    pub message: String,
    pub is_import_error: bool,
}

/// `PackageLibrary.Load`: every `*.bdeck` of the directory, in ordinal path order.
pub fn load(directory: &Path) -> Result<Vec<LibraryPackage>, LibraryLoadError> {
    if !directory.is_dir() {
        return Err(LibraryLoadError {
            message: format!("Le dossier de la bibliothèque est introuvable : {}", directory.display()),
            is_import_error: false,
        });
    }
    let entries = std::fs::read_dir(directory).map_err(|error| LibraryLoadError {
        message: error.to_string(),
        is_import_error: false,
    })?;
    let mut paths: Vec<_> = entries
        .filter_map(Result::ok)
        .map(|entry| entry.path())
        .filter(|path| path.is_file())
        .filter(|path| path.extension().is_some_and(|extension| extension.eq_ignore_ascii_case("bdeck")))
        .collect();
    paths.sort_by(|left, right| {
        left.to_string_lossy().encode_utf16().cmp(right.to_string_lossy().encode_utf16())
    });
    paths
        .into_iter()
        .map(|path| {
            let package = read_package_file(&path, "fr")
                .map_err(|message| LibraryLoadError { message, is_import_error: true })?;
            Ok(LibraryPackage {
                id: path.file_stem().map(|stem| stem.to_string_lossy().into_owned()).unwrap_or_default(),
                package,
            })
        })
        .collect()
}

/// `PackageLibrary.Download`: copies the package into the store, linked to its library entry.
pub fn download(
    connection: &mut Connection,
    library_package: &LibraryPackage,
    downloaded_at: DateTime<Utc>,
) -> Result<(String, String), ImportError> {
    let records = library_package
        .package
        .create_records(library_package.title(), downloaded_at)
        .map_err(ImportError::Invalid)?;
    create_package(connection, &records, Some(&library_package.id))?;
    Ok((records.package.id, records.package.name))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::storage::cards::get_cards;
    use crate::storage::imports::get_library_package_links;
    use crate::storage::packages::tests::database;
    use crate::storage::packages::{delete_package, get_package_summaries, rename_package};
    use crate::transfer::tests::temporary_directory;
    use crate::transfer::{bdeck, deck_text, markdown};

    pub(crate) fn bundled_directory() -> std::path::PathBuf {
        Path::new(env!("CARGO_MANIFEST_DIR")).join("resources").join("default-packages")
    }

    #[test]
    fn loads_every_bundled_package_in_file_order() {
        let packages = load(&bundled_directory()).unwrap();
        assert_eq!(packages.len(), 39);
        assert_eq!(packages.iter().map(LibraryPackage::card_count).sum::<usize>(), 7700);
        let mut names: Vec<_> = std::fs::read_dir(bundled_directory())
            .unwrap()
            .map(|entry| entry.unwrap().path().file_stem().unwrap().to_string_lossy().into_owned())
            .collect();
        names.sort();
        assert_eq!(packages.iter().map(|package| package.id.clone()).collect::<Vec<_>>(), names);
        assert_eq!(packages[0].title(), "AB-400 Microsoft Power Platform Developer");
    }

    #[test]
    fn bundled_literal_fields_use_minimal_escaping() {
        for entry in std::fs::read_dir(bundled_directory()).unwrap() {
            let deck = bdeck::read(&std::fs::read(entry.unwrap().path()).unwrap()).unwrap();
            for card in &deck.cards {
                for text in [&card.instructions, &card.question, &card.answer].into_iter().flatten() {
                    let tokens = markdown::parse(Some(text)).unwrap();
                    if tokens.iter().any(|token| token.kind != markdown::MarkdownKind::Text || token.bold || token.italic) {
                        continue;
                    }
                    let literal: String = tokens.iter().map(|token| token.value.as_str()).collect();
                    assert_eq!(&deck_text::escape(&literal, false, false).unwrap(), text, "{}", card.uid);
                }
            }
        }
    }

    #[test]
    fn invalid_or_missing_libraries_fail() {
        let directory = temporary_directory("library");
        std::fs::copy(bundled_directory().join("01-ab-400-microsoft-power-platform-developer.bdeck"), directory.join("01-valid.bdeck")).unwrap();
        std::fs::write(directory.join("02-invalid.bdeck"), "{}").unwrap();
        assert!(load(&directory).unwrap_err().is_import_error);
        let missing = load(&directory.join("missing")).unwrap_err();
        assert!(!missing.is_import_error);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn download_copies_cards_links_the_entry_and_rejects_duplicates() {
        let packages = load(&bundled_directory()).unwrap();
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let entry = &packages[4];
        let (id, name) = download(&mut connection, entry, Utc::now()).unwrap();
        assert_eq!(name, entry.title());
        let cards = get_cards(&connection, &id, true).unwrap();
        assert_eq!(cards.len(), entry.card_count());
        for (stored, expected) in cards.iter().zip(&entry.package.cards) {
            assert_eq!((&stored.question, &stored.answer, &stored.tags), (&expected.question, &expected.answer, &expected.tags));
        }
        assert_eq!(get_library_package_links(&connection).unwrap()[&entry.id], id);
        assert!(matches!(download(&mut connection, entry, Utc::now()), Err(ImportError::Storage(_))));
        assert_eq!(get_package_summaries(&connection).unwrap().len(), 1);

        assert!(rename_package(&connection, &id, "Mon paquet").unwrap());
        assert_eq!(get_library_package_links(&connection).unwrap()[&entry.id], id);
        assert!(delete_package(&mut connection, &id).unwrap());
        assert!(get_library_package_links(&connection).unwrap().is_empty());
        let (again, _) = download(&mut connection, entry, Utc::now()).unwrap();
        assert_eq!(get_library_package_links(&connection).unwrap()[&entry.id], again);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }
}
