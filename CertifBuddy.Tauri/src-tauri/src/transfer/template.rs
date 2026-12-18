/// Port of `DeckImportTemplate.CreateYaml`. The v1 raw string literal keeps the CRLF line
/// endings of its source file, so the downloaded template is byte-identical with them.
pub fn create_yaml() -> String {
    [
        "schemaVersion: 2",
        "title: Mon deck de révision",
        "language: fr",
        "cards:",
        "  - question: \"Que signifie **DNS** ?\"",
        "    answer: \"Domain Name System.\"",
        "    tags: [reseau]",
        "  - instructions: \"Choisissez la bonne réponse, puis révélez la correction.\"",
        "    question: \"{{service}}\"",
        "    elements:",
        "      - id: service",
        "        kind: radio",
        "        section: question",
        "        options:",
        "          - id: dns",
        "            label: Résolution de noms",
        "          - id: dhcp",
        "            label: Attribution d'adresses",
        "        expected: dns",
    ]
    .join("\r\n")
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::core::deck::DeckElement;
    use crate::transfer::bdeck;
    use crate::transfer::parser::tests::Fixture;

    #[test]
    fn template_matches_the_v1_source_and_compiles_into_an_importable_deck() {
        let v1 = include_str!("../../../../CertifBuddy.Core/DeckImportTemplate.cs").replace("\r\n", "\n");
        let start = v1.find("schemaVersion").unwrap();
        let end = v1.find("expected: dns").unwrap() + "expected: dns".len();
        let expected = v1[start..end].replace("\n        ", "\n");
        assert_eq!(create_yaml().replace("\r\n", "\n"), expected);

        let fixture = Fixture::new();
        let deck = bdeck::read(&bdeck::write(&fixture.parse(&create_yaml()).unwrap(), true).unwrap()).unwrap();
        assert_eq!(deck.cards.len(), 2);
        assert!(matches!(deck.cards[1].elements[..], [DeckElement::Choice(_)]));
    }
}
