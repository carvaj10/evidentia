using Evidentia.Modules.Analyses.Domain.Analyses;

namespace Evidentia.Modules.Analyses.UnitTests.Domain;

public sealed class CitationVerifierTests
{
    private const string Description = "Compré la moto el 3 de marzo y el motor falló a las dos semanas.";

    private static readonly Guid InvoiceId = Guid.NewGuid();
    private static readonly Guid ChatId = Guid.NewGuid();

    private static readonly CitationSources Sources = new(
        Description,
        [
            new CitedPage(InvoiceId, 1, "FACTURA 001\nMoto XR-150   Total: $4.500.000\nGarantía: 12 meses"),
            new CitedPage(InvoiceId, 2, "Condiciones: la garantía no cubre “uso indebido” — ver anexo."),
            new CitedPage(ChatId, 1, "Taller: el daño es por falta de aceite, no aplica garantía."),
        ]);

    [Theory]
    [InlineData("Garantía: 12 meses")]
    [InlineData("garantía: 12 MESES")] // case
    [InlineData("Moto XR-150 Total: $4.500.000")] // runs of spaces and line breaks
    [InlineData("FACTURA 001 Moto XR-150")] // a line break
    public void Verify_Should_KeepAQuoteFoundInTheCitedPage(string quote)
    {
        // Act
        VerifiedReport verified = CitationVerifier.Verify(ReportWith(Finding(Evidence(InvoiceId, 1, quote))), Sources);

        // Assert
        verified.Report.Findings.ShouldHaveSingleItem().Citations.ShouldHaveSingleItem().Quote.ShouldBe(quote);
        verified.DiscardedCitations.ShouldBe(0);
    }

    [Fact]
    public void Verify_Should_IgnoreTypographicQuotesAndDashes()
    {
        // Act - the page has “ ” and —; the model wrote " and -
        VerifiedReport verified = CitationVerifier.Verify(
            ReportWith(Finding(Evidence(InvoiceId, 2, "no cubre \"uso indebido\" - ver anexo"))),
            Sources);

        // Assert
        verified.Report.Findings.ShouldHaveSingleItem();
    }

    [Fact]
    public void Verify_Should_AcceptAQuoteOfTheCaseDescription()
    {
        // Act
        VerifiedReport verified = CitationVerifier.Verify(
            ReportWith(Finding(new Citation(CitationSource.Description, null, null, "el motor falló a las dos semanas"))),
            Sources);

        // Assert
        verified.Report.Findings.ShouldHaveSingleItem();
    }

    [Theory]
    [MemberData(nameof(InvalidCitations))]
    public void Verify_Should_DropACitationThatTheTextDoesNotBackUp(Citation citation)
    {
        // Arrange - the second citation is fine, so the finding stays
        Citation valid = Evidence(InvoiceId, 1, "Garantía: 12 meses");

        // Act
        VerifiedReport verified = CitationVerifier.Verify(ReportWith(Finding(citation, valid)), Sources);

        // Assert
        verified.Report.Findings.ShouldHaveSingleItem().Citations.ShouldBe([valid]);
        verified.DiscardedCitations.ShouldBe(1);
        verified.DiscardedItems.ShouldBe(0);
    }

    public static TheoryData<Citation> InvalidCitations() =>
    [
        Evidence(InvoiceId, 1, "Garantía: 24 meses"), // not what the page says
        Evidence(InvoiceId, 2, "Garantía: 12 meses"), // right text, wrong page
        Evidence(ChatId, 1, "Garantía: 12 meses"), // right text, wrong evidence
        Evidence(Guid.NewGuid(), 1, "Garantía: 12 meses"), // an evidence that was not sent
        new Citation(CitationSource.Evidence, InvoiceId, null, "Garantía: 12 meses"), // no page
        new Citation(CitationSource.Evidence, null, 1, "Garantía: 12 meses"), // no evidence
        new Citation(CitationSource.Description, null, null, "Garantía: 12 meses"), // not in the description
        Evidence(InvoiceId, 1, "12"), // too short to prove anything
        Evidence(InvoiceId, 1, "   "),
    ];

    [Fact]
    public void Verify_Should_DropAFindingLeftWithoutCitations()
    {
        // Arrange
        AgentReport report = ReportWith(
            Finding(Evidence(InvoiceId, 1, "Garantía: 12 meses")),
            Finding(Evidence(InvoiceId, 1, "Garantía de por vida")),
            Finding());

        // Act
        VerifiedReport verified = CitationVerifier.Verify(report, Sources);

        // Assert
        verified.Report.Findings.ShouldHaveSingleItem();
        verified.DiscardedCitations.ShouldBe(1);
        verified.DiscardedItems.ShouldBe(2);
    }

    [Fact]
    public void Verify_Should_KeepAContradiction_OnlyWithBothSidesCited()
    {
        // Arrange
        var bothSides = new Contradiction(
            "The invoice grants a 12-month warranty",
            "The workshop refuses the warranty",
            null,
            [Evidence(InvoiceId, 1, "Garantía: 12 meses"), Evidence(ChatId, 1, "no aplica garantía")]);
        var oneSide = new Contradiction(
            "The invoice grants a 12-month warranty",
            "The seller promised free repairs",
            null,
            [Evidence(InvoiceId, 1, "Garantía: 12 meses"), Evidence(ChatId, 1, "reparación gratis")]);

        // Act
        VerifiedReport verified = CitationVerifier.Verify(
            ReportWith(contradictions: [bothSides, oneSide]),
            Sources);

        // Assert
        verified.Report.Contradictions.ShouldHaveSingleItem().StatementB.ShouldBe("The workshop refuses the warranty");
        verified.DiscardedItems.ShouldBe(1);
    }

    [Fact]
    public void Verify_Should_DropTimelineEventsWithoutSupport_AndKeepGapsAndSummary()
    {
        // Arrange
        var supported = new TimelineEvent(
            new DateTimeOffset(2026, 3, 3, 0, 0, 0, TimeSpan.Zero),
            "Purchase",
            [new Citation(CitationSource.Description, null, null, "Compré la moto el 3 de marzo")]);
        var invented = new TimelineEvent(
            new DateTimeOffset(2026, 3, 10, 0, 0, 0, TimeSpan.Zero),
            "First repair",
            [Evidence(ChatId, 1, "primera reparación")]);
        var gap = new Gap("No written complaint", "Nothing shows a complaint to the seller.", Severity.High);
        AgentReport report = ReportWith(timeline: [supported, invented], gaps: [gap]) with { Summary = "Warranty refused." };

        // Act
        VerifiedReport verified = CitationVerifier.Verify(report, Sources);

        // Assert
        verified.Report.Timeline.ShouldHaveSingleItem().Description.ShouldBe("Purchase");
        verified.Report.Gaps.ShouldBe([gap]);
        verified.Report.Summary.ShouldBe("Warranty refused.");
        verified.Report.Agent.ShouldBe(AnalysisAgent.Investigator);
    }

    [Fact]
    public void Verify_Should_DropDescriptionCitations_WhenTheCaseHasNoDescription()
    {
        // Arrange
        var sources = new CitationSources(caseDescription: null, []);

        // Act
        VerifiedReport verified = CitationVerifier.Verify(
            ReportWith(Finding(new Citation(CitationSource.Description, null, null, "el motor falló"))),
            sources);

        // Assert
        verified.Report.Findings.ShouldBeEmpty();
    }

    private static Citation Evidence(Guid evidenceId, int page, string quote) =>
        new(CitationSource.Evidence, evidenceId, page, quote);

    private static Finding Finding(params Citation[] citations) =>
        new("Warranty", null, Severity.Medium, citations);

    private static AgentReport ReportWith(params Finding[] findings) =>
        new(AnalysisAgent.Investigator, null, null, findings, [], [], []);

    private static AgentReport ReportWith(
        IReadOnlyList<Contradiction>? contradictions = null,
        IReadOnlyList<TimelineEvent>? timeline = null,
        IReadOnlyList<Gap>? gaps = null) =>
        new(AnalysisAgent.Investigator, null, null, [], contradictions ?? [], timeline ?? [], gaps ?? []);
}
