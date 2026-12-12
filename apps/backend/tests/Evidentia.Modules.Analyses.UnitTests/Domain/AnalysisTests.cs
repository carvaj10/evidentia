using Evidentia.Modules.Analyses.Domain.Analyses;

namespace Evidentia.Modules.Analyses.UnitTests.Domain;

public sealed class AnalysisTests
{
    private static readonly Guid CaseId = Guid.NewGuid();
    private static readonly Guid RunId = Guid.NewGuid();
    private static readonly Guid EvidenceId = Guid.NewGuid();

    [Fact]
    public void ForDocument_Should_KeepTheVerifiedContent_AndRaiseEvidenceAnalyzed()
    {
        // Arrange
        VerifiedReport report = Verified(confidence: 0.8);

        // Act
        var analysis = Analysis.ForDocument(CaseId, RunId, EvidenceId, report);

        // Assert
        analysis.Scope.ShouldBe(AnalysisScope.Document);
        analysis.EvidenceId.ShouldBe(EvidenceId);
        analysis.CaseId.ShouldBe(CaseId);
        analysis.RunId.ShouldBe(RunId);
        analysis.Agent.ShouldBe(AnalysisAgent.Investigator);
        analysis.Confidence.ShouldBe(0.8);
        analysis.Findings.ShouldHaveSingleItem().Title.ShouldBe("Warranty");

        EvidenceAnalyzedDomainEvent analyzed = analysis.DomainEvents.OfType<EvidenceAnalyzedDomainEvent>().Single();
        analyzed.AnalysisId.ShouldBe(analysis.Id);
        analyzed.EvidenceId.ShouldBe(EvidenceId);
    }

    [Fact]
    public void ForCase_Should_HaveNoEvidence_AndRaiseNothing()
    {
        // Act
        var analysis = Analysis.ForCase(CaseId, RunId, Verified());

        // Assert
        analysis.Scope.ShouldBe(AnalysisScope.Case);
        analysis.EvidenceId.ShouldBeNull();
        analysis.DomainEvents.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.5)]
    public void Create_Should_RejectAConfidenceOutOfRange(double confidence)
    {
        // Act
        Action act = () => Analysis.ForCase(CaseId, RunId, Verified(confidence));

        // Assert
        act.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MarkStale_Should_OnlyAffectCaseAnalyses()
    {
        // Arrange
        var caseAnalysis = Analysis.ForCase(CaseId, RunId, Verified());
        var documentAnalysis = Analysis.ForDocument(CaseId, RunId, EvidenceId, Verified());

        // Act
        caseAnalysis.MarkStale();
        documentAnalysis.MarkStale();

        // Assert
        caseAnalysis.Stale.ShouldBeTrue();
        documentAnalysis.Stale.ShouldBeFalse();
    }

    private static VerifiedReport Verified(double? confidence = null)
    {
        var sources = new CitationSources(null, [new CitedPage(EvidenceId, 1, "Garantía: 12 meses")]);
        var finding = new Finding(
            "Warranty",
            null,
            Severity.Medium,
            [new Citation(CitationSource.Evidence, EvidenceId, 1, "Garantía: 12 meses")]);

        return CitationVerifier.Verify(new AgentReport(AnalysisAgent.Investigator, null, confidence, [finding], [], [], []), sources);
    }
}
