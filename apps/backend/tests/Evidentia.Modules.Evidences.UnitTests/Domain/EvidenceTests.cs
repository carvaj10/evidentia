using Evidentia.Common.Domain;
using Evidentia.Modules.Evidences.Domain.Evidences;

namespace Evidentia.Modules.Evidences.UnitTests.Domain;

public sealed class EvidenceTests
{
    private static readonly Guid CaseId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly string Sha256 = new('a', 64);

    [Fact]
    public void Create_Should_StoreTheFileUnderTheCase_NamedAfterTheId()
    {
        // Act
        Evidence evidence = NewEvidence("Invoice March.PDF");

        // Assert
        evidence.StoragePath.ShouldBe($"cases/{CaseId:D}/evidences/{evidence.Id:D}.pdf");
        evidence.FileName.ShouldBe("Invoice March.PDF");
        evidence.Type.ShouldBe(EvidenceType.Pdf);
        evidence.ContentType.ShouldBe("application/pdf");
        evidence.Status.ShouldBe(EvidenceStatus.Uploaded);
        evidence.UploadedBy.ShouldBe(UserId);

        EvidenceUploadedDomainEvent uploaded = evidence.DomainEvents.OfType<EvidenceUploadedDomainEvent>().Single();
        uploaded.EvidenceId.ShouldBe(evidence.Id);
        uploaded.CaseId.ShouldBe(CaseId);
    }

    [Theory]
    [InlineData(@"C:\fakepath\invoice.pdf", "invoice.pdf")]
    [InlineData("folder/invoice.pdf", "invoice.pdf")]
    [InlineData(" invoice\u0007.pdf ", "invoice.pdf")]
    public void Create_Should_KeepOnlyTheFileName(string fileName, string expected)
    {
        // Act
        Evidence evidence = NewEvidence(fileName);

        // Assert
        evidence.FileName.ShouldBe(expected);
    }

    [Fact]
    public void StartProcessing_Should_AllowARedelivery_WhileProcessing()
    {
        // Arrange
        Evidence evidence = NewEvidence();

        // Act
        Result first = evidence.StartProcessing();
        Result again = evidence.StartProcessing();

        // Assert
        first.IsSuccess.ShouldBeTrue();
        again.IsSuccess.ShouldBeTrue();
        evidence.Status.ShouldBe(EvidenceStatus.Processing);
    }

    [Fact]
    public void StartProcessing_Should_Fail_WhenAlreadyProcessed()
    {
        // Arrange
        Evidence evidence = ProcessedEvidence();

        // Act
        Result result = evidence.StartProcessing();

        // Assert
        result.Error.ShouldBe(EvidenceErrors.InvalidStatus(evidence.Id, EvidenceStatus.Processed));
    }

    [Fact]
    public void MarkProcessed_Should_KeepThePages_AndRaiseProcessed()
    {
        // Arrange
        Evidence evidence = NewEvidence();
        evidence.StartProcessing();

        // Act
        Result result = evidence.MarkProcessed([EvidencePage.Create(1, "one"), EvidencePage.Create(2, "two")]);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        evidence.Status.ShouldBe(EvidenceStatus.Processed);
        evidence.Pages.Select(p => p.Number).ShouldBe([1, 2]);
        evidence.DomainEvents.OfType<EvidenceProcessedDomainEvent>().Single().Pages.ShouldBe(2);
    }

    [Fact]
    public void MarkProcessed_Should_Fail_WhenNotProcessing()
    {
        // Arrange
        Evidence evidence = NewEvidence();

        // Act
        Result result = evidence.MarkProcessed([EvidencePage.Create(1, "one")]);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.InvalidStatus(evidence.Id, EvidenceStatus.Uploaded));
        evidence.Pages.ShouldBeEmpty();
    }

    [Fact]
    public void MarkFailed_Should_KeepTheReason_AndRaiseFailed()
    {
        // Arrange
        Evidence evidence = NewEvidence();
        evidence.StartProcessing();

        // Act
        Result result = evidence.MarkFailed(EvidenceErrors.ExtractionFailed);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        evidence.Status.ShouldBe(EvidenceStatus.Failed);
        evidence.FailureCode.ShouldBe("Evidences.ExtractionFailed");
        evidence.DomainEvents.OfType<EvidenceFailedDomainEvent>().Single().ErrorCode.ShouldBe("Evidences.ExtractionFailed");
    }

    [Fact]
    public void RequestExtraction_Should_ResetAFailedEvidence()
    {
        // Arrange
        Evidence evidence = NewEvidence();
        evidence.StartProcessing();
        evidence.MarkFailed(EvidenceErrors.DocumentEngineUnavailable);

        // Act
        Result result = evidence.RequestExtraction();

        // Assert
        result.IsSuccess.ShouldBeTrue();
        evidence.Status.ShouldBe(EvidenceStatus.Uploaded);
        evidence.FailureCode.ShouldBeNull();
    }

    [Fact]
    public void RequestExtraction_Should_Fail_WhileProcessing()
    {
        // Arrange
        Evidence evidence = NewEvidence();
        evidence.StartProcessing();

        // Act
        Result result = evidence.RequestExtraction();

        // Assert
        result.Error.ShouldBe(EvidenceErrors.InvalidStatus(evidence.Id, EvidenceStatus.Processing));
    }

    [Fact]
    public void EvidencePage_Should_DropNulCharacters_ThatPostgreSqlCannotStore()
    {
        // Act
        var page = EvidencePage.Create(1, "Total:\0 $100");

        // Assert
        page.Text.ShouldBe("Total: $100");
    }

    private static Evidence NewEvidence(string fileName = "invoice.pdf") =>
        Evidence.Create(CaseId, UserId, fileName, EvidenceFileFormat.FromFileName(fileName)!, 1234, Sha256);

    private static Evidence ProcessedEvidence()
    {
        Evidence evidence = NewEvidence();
        evidence.StartProcessing();
        evidence.MarkProcessed([EvidencePage.Create(1, "one")]);

        return evidence;
    }

    [Fact]
    public void Delete_Should_RaiseDeleted_WithTheFileToRemove_WhenTheUploaderDeletes()
    {
        // Arrange
        Evidence evidence = ProcessedEvidence();

        // Act
        Result result = evidence.Delete(UserId, isCaseOwner: false);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        EvidenceDeletedDomainEvent deleted = evidence.DomainEvents.OfType<EvidenceDeletedDomainEvent>().Single();
        deleted.EvidenceId.ShouldBe(evidence.Id);
        deleted.CaseId.ShouldBe(CaseId);
        deleted.StoragePath.ShouldBe(evidence.StoragePath);
    }

    [Fact]
    public void Delete_Should_BeAllowed_ToTheCaseOwner()
    {
        // Arrange
        Evidence evidence = NewEvidence();

        // Act
        Result result = evidence.Delete(Guid.NewGuid(), isCaseOwner: true);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Delete_Should_Fail_ForSomeoneWhoNeitherUploadedItNorOwnsTheCase()
    {
        // Arrange
        Evidence evidence = NewEvidence();

        // Act
        Result result = evidence.Delete(Guid.NewGuid(), isCaseOwner: false);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.CannotDelete);
        evidence.DomainEvents.OfType<EvidenceDeletedDomainEvent>().ShouldBeEmpty();
    }

    [Fact]
    public void Delete_Should_Fail_WhileTheEngineReadsIt()
    {
        // Arrange
        Evidence evidence = NewEvidence();
        evidence.StartProcessing();

        // Act
        Result result = evidence.Delete(UserId, isCaseOwner: true);

        // Assert
        result.Error.ShouldBe(EvidenceErrors.InvalidStatus(evidence.Id, EvidenceStatus.Processing));
    }
}
