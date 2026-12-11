using System.Net;
using Evidentia.IntegrationTests.Infrastructure;
using Evidentia.Modules.Evidences.Domain.Evidences;
using Evidentia.Modules.Evidences.Infrastructure.Database;
using Evidentia.Modules.Evidences.PublicApi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Evidentia.IntegrationTests.Evidences.EvidenceRequests;

namespace Evidentia.IntegrationTests.Evidences;

// IEvidencesApi: what Analyses reads (and cites) from Evidences.
public sealed class EvidencesApiTests(EvidentiaApiFactory factory) : IntegrationTestBase(factory)
{
    [Fact]
    public async Task GetProcessedAsync_Should_ReturnOnlyProcessedEvidences_WithTheirPagesInOrder()
    {
        // Arrange
        TestSession owner = await SignInAsync();
        Guid caseId = await CreateCaseAsync(owner);
        Guid invoiceId = await UploadPdfAsync(owner, caseId, "invoice.pdf");
        Guid emptyScanId = await UploadPdfAsync(owner, caseId, "blank-scan.pdf");
        Guid notExtractedId = await UploadPdfAsync(owner, caseId, "pending.pdf");

        await ExtractAsync(owner, caseId, invoiceId, "Invoice 001", "Warranty: 12 months");
        await ExtractAsync(owner, caseId, emptyScanId);

        // Act
        IReadOnlyList<ProcessedEvidence> evidences = await GetProcessedAsync(caseId);

        // Assert
        evidences.Select(e => e.Id).ShouldBe([invoiceId, emptyScanId]);
        evidences.ShouldNotContain(e => e.Id == notExtractedId);

        ProcessedEvidence invoice = evidences[0];
        invoice.CaseId.ShouldBe(caseId);
        invoice.Type.ShouldBe("pdf");
        invoice.FileName.ShouldBe("invoice.pdf");
        invoice.Pages.ShouldBe([new EvidencePageText(1, "Invoice 001"), new EvidencePageText(2, "Warranty: 12 months")]);

        evidences[1].Pages.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetProcessedAsync_Should_ReturnNothing_ForACaseWithoutEvidence()
    {
        // Act
        IReadOnlyList<ProcessedEvidence> evidences = await GetProcessedAsync(Guid.NewGuid());

        // Assert
        evidences.ShouldBeEmpty();
    }

    private async Task<IReadOnlyList<ProcessedEvidence>> GetProcessedAsync(Guid caseId)
    {
        using IServiceScope scope = Factory.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IEvidencesApi>().GetProcessedAsync(caseId);
    }

    private async Task ExtractAsync(TestSession owner, Guid caseId, Guid evidenceId, params string[] pages)
    {
        await Factory.Engines.StubPostAsync(
            $"{EngineSimulator.DocumentEnginePath}/extract",
            new { EvidenceId = evidenceId },
            HttpStatusCode.OK,
            new { Pages = pages.Select((text, index) => new { Number = index + 1, Text = text }) });

        HttpResponseMessage response = await owner.Client.PostAsync(
            new Uri($"/api/cases/{caseId}/evidences/{evidenceId}/extract", UriKind.Relative), content: null);
        response.EnsureSuccessStatusCode();

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        while (await QueryDbAsync<EvidencesDbContext, EvidenceStatus>(db =>
                   db.Set<Evidence>().Where(e => e.Id == evidenceId).Select(e => e.Status).SingleAsync()) != EvidenceStatus.Processed)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), cancellation.Token);
        }
    }
}
