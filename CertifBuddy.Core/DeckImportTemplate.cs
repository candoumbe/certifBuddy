namespace CertifBuddy.Core;

public static class DeckImportTemplate
{
    public static string CreateYaml() => """
        schemaVersion: 2
        title: Mon deck de révision
        language: fr
        cards:
          - question: "Que signifie **DNS** ?"
            answer: "Domain Name System."
            tags: [reseau]
          - instructions: "Choisissez la bonne réponse, puis révélez la correction."
            question: "{{service}}"
            elements:
              - id: service
                kind: radio
                section: question
                options:
                  - id: dns
                    label: Résolution de noms
                  - id: dhcp
                    label: Attribution d'adresses
                expected: dns
        """;
}
