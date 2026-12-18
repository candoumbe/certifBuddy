use serde::Serialize;

/// Port of `DeckDiagnosticCard`.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DeckDiagnosticCard {
    pub index: usize,
    pub uid: Option<String>,
}

/// Port of `DeckDiagnostic`.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DeckDiagnostic {
    pub severity: String,
    pub code: String,
    pub message: String,
    pub path: Option<String>,
    pub line: Option<usize>,
    pub column: Option<usize>,
    pub card: Option<DeckDiagnosticCard>,
}

/// A v1 `InvalidDataException` or `DeckSourceException` carrying its deck diagnostic.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DeckError {
    /// The v1 exception message.
    pub message: String,
    pub diagnostic: DeckDiagnostic,
    /// `Some(path)` for a `DeckSourceException` (YAML source error).
    pub source_path: Option<String>,
}

impl DeckError {
    /// `DeckDiagnostics.Invalid(code, message, path)`.
    pub fn invalid(code: &str, message: impl Into<String>, path: Option<&str>) -> Self {
        let message = message.into();
        Self {
            message: match path {
                Some(path) => format!("{path}: {message}"),
                None => message.clone(),
            },
            diagnostic: DeckDiagnostic {
                severity: "error".into(),
                code: code.into(),
                message,
                path: path.map(str::to_owned),
                line: None,
                column: None,
                card: None,
            },
            source_path: None,
        }
    }

    /// `new DeckSourceException(path, line, detail, code, column)`.
    pub fn source(
        path: &str,
        line: Option<usize>,
        detail: impl Into<String>,
        code: &str,
        column: Option<usize>,
    ) -> Self {
        let detail = detail.into();
        Self {
            message: match line {
                Some(line) => format!("{path}, ligne {line}: {detail}"),
                None => format!("{path}: {detail}"),
            },
            diagnostic: DeckDiagnostic {
                severity: "error".into(),
                code: code.into(),
                message: detail,
                path: Some(path.to_owned()),
                line,
                column,
                card: None,
            },
            source_path: Some(path.to_owned()),
        }
    }

    pub fn code(&self) -> &str {
        &self.diagnostic.code
    }

    pub fn with_card(mut self, index: usize, uid: Option<String>) -> Self {
        self.diagnostic.card = Some(DeckDiagnosticCard { index, uid });
        self
    }
}

impl std::fmt::Display for DeckError {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        formatter.write_str(&self.message)
    }
}

impl std::error::Error for DeckError {}

pub type DeckResult<T> = Result<T, DeckError>;
