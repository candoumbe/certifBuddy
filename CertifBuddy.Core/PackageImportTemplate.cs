namespace CertifBuddy.Core;

public static class PackageImportTemplate
{
    public static string CreateJson()
    {
        return """
            {
              "format": "certif-buddy",
              "schemaVersion": 1,
              "title": "Mon paquet de révision",
              "cards": [
                {
                  "question": "Remplacez cette question",
                  "answer": "Remplacez cette réponse",
                  "explanation": "Explication facultative",
                  "language": "fr",
                  "tags": ["exemple"]
                }
              ]
            }
            """;
    }
}
