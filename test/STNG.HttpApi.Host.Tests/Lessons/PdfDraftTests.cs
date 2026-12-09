using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using Volo.Abp.PermissionManagement;
using STNG.Permissions;
using STNG.FileManagement;
using STNG.Lessons;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace STNG;

public class PdfDraftFixture : AuthenticationHostFixture
{
    private readonly DirectoryInfo storage = Directory.CreateTempSubdirectory("STNG-PdfUpload-");

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (storage.Exists) storage.Delete(recursive:true);
    }

    public SyntheticPdfProvider Provider { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_,config) => config.AddInMemoryCollection(new Dictionary<string,string?>
            { ["FileManagement:StorageRoot"] = storage.FullName }));
        builder.ConfigureTestServices(s =>
        {
            s.Configure<AbpBackgroundJobWorkerOptions>(o => o.JobPollPeriod = 250);
            s.AddSingleton<IPdfLessonDraftProvider>(Provider);
        });
    }
}

public class SyntheticPdfProvider : IPdfLessonDraftProvider
{
    public int Calls;
    public Task<IReadOnlyList<PdfLessonSection>> ProposeAsync(IReadOnlyList<PdfTextPage> pages,int? count,CancellationToken token)
    {
        Assert.Equal(2,pages.Count);
        Assert.Equal(new PdfTextPage(1,"Rain fills rivers."),pages[0]);
        Assert.Equal(new PdfTextPage(2,"\u0645\u0627\u0621 \u0628\u0627\u0631\u062f"),pages[1]);
        Interlocked.Increment(ref Calls);
        return Task.FromResult<IReadOnlyList<PdfLessonSection>>(pages.Select(p => new PdfLessonSection(
            $"Page {p.Number}",p.Text,p.Number,p.Number)).ToList());
    }
}

[CollectionDefinition("PDF imports",DisableParallelization=true)]
public class PdfDraftCollection : ICollectionFixture<PdfDraftFixture> { }

[Collection("PDF imports")]
public class PdfDraftTests(PdfDraftFixture host)
{
    private static byte[] SamplePdf()
    {
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        string[] objects = ["<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << >> >>"];
        foreach (var obj in objects)
        {
            offsets.Add(pdf.Length);
            pdf.Append($"{offsets.Count} 0 obj\n{obj}\nendobj\n");
        }
        var start = pdf.Length;
        pdf.Append("xref\n0 4\n0000000000 65535 f \n");
        foreach (var offset in offsets) pdf.Append($"{offset:D10} 00000 n \n");
        pdf.Append($"trailer\n<< /Size 4 /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    [Fact]
    public async Task Import_is_scoped_and_creates_only_explicitly_reviewed_unpublished_drafts()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var other = await api.ParentAsync();
        var otherFamily = await api.CreateAsync(other);
        async Task<HttpResponseMessage> Upload(FamilyTestActor actor, byte[] bytes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,"/api/files");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",actor.Token);
            var form = new MultipartFormDataContent();
            request.Content = form;
            var part = new ByteArrayContent(bytes);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(part,"file","water.pdf");
            return await host.Client.SendAsync(request);
        }

        async Task<Guid> UploadReadyPdf(byte[] bytes)
        {
            using var response = await Upload(owner,bytes);
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            var asset = (await response.Content.ReadFromJsonAsync<FileAssetDto>())!;
            Assert.Equal(FileAssetStatus.Ready,asset.Status);
            Assert.Equal(bytes.Length,asset.SizeInBytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)),asset.ContentHash,ignoreCase:true);
            return asset.Id;
        }

        using var resource = typeof(PdfDraftTests).Assembly.GetManifestResourceStream("SyntheticWater.pdf")!;
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        var pdf = buffer.ToArray();
        using var denied = await Upload(other,pdf);
        Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        await host.InUnitAsync(sp => sp.GetRequiredService<IPermissionManager>()
            .SetForUserAsync(owner.UserId,STNGPermissions.Files.Upload,true));
        var fileId = await UploadReadyPdf(pdf);
        string Route(Guid id) => $"/api/families/{id}/library/pdf-imports";
        var input = new StartPdfImportDto(Guid.NewGuid(),fileId,2);
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(other,HttpMethod.Post,Route(otherFamily.Id),input)).StatusCode);
        var start = await api.SendAsync(owner,HttpMethod.Post,Route(family.Id),input);
        Assert.Equal(HttpStatusCode.Accepted,start.StatusCode);
        var id = (await start.Content.ReadFromJsonAsync<PdfImportDto>())!.Id;
        var replay = await api.SendAsync(owner,HttpMethod.Post,Route(family.Id),input);
        Assert.Equal(id,(await replay.Content.ReadFromJsonAsync<PdfImportDto>())!.Id);
        var path = $"{Route(family.Id)}/{id}";
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        PdfImportDto review;
        while (true)
        {
            var response = await api.SendAsync(owner,HttpMethod.Get,path);
            response.EnsureSuccessStatusCode();
            review = (await response.Content.ReadFromJsonAsync<PdfImportDto>())!;
            if (review.Sections != null) break;
            await Task.Delay(250,deadline.Token);
        }
        var blankFile = await UploadReadyPdf(SamplePdf());
        var unsupported = new StartPdfImportDto(Guid.NewGuid(),blankFile,1);
        var blankStart = await api.SendAsync(owner,HttpMethod.Post,Route(family.Id),unsupported);
        Assert.Equal(HttpStatusCode.Accepted,blankStart.StatusCode);
        var blankId = (await blankStart.Content.ReadFromJsonAsync<PdfImportDto>())!.Id;
        var blankPath = $"{Route(family.Id)}/{blankId}";
        PdfImportDto blank;
        using var blankDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        do
        {
            var response = await api.SendAsync(owner,HttpMethod.Get,blankPath);
            response.EnsureSuccessStatusCode();
            blank = (await response.Content.ReadFromJsonAsync<PdfImportDto>())!;
            if (blank.ExtractionFailure == null) await Task.Delay(250,blankDeadline.Token);
        } while (blank.ExtractionFailure == null);
        Assert.Equal("MissingTextLayer",blank.ExtractionFailure);
        Assert.Null(blank.Sections);
        Assert.Null(blank.DraftIds);
        Assert.Equal(HttpStatusCode.Conflict,(await api.SendAsync(owner,HttpMethod.Post,blankPath+"/accept",new AcceptPdfImportDto(blank.Version,[0]))).StatusCode);
        Assert.Equal(1,host.Provider.Calls);
        Assert.Null(review.DraftIds);
        Assert.Equal("Rain fills rivers.",review.Sections![0].Content);
        Assert.Equal("\u0645\u0627\u0621 \u0628\u0627\u0631\u062f",review.Sections[1].Content);
        var changed = await api.SendAsync(owner,HttpMethod.Put,path+"/sections",new AdjustPdfImportDto(review.Version,[new("Reviewed","Adjusted content",1,1)]));
        changed.EnsureSuccessStatusCode();
        var adjusted = (await changed.Content.ReadFromJsonAsync<PdfImportDto>())!;
        Assert.Equal(HttpStatusCode.Conflict,(await api.SendAsync(owner,HttpMethod.Post,path+"/accept",new AcceptPdfImportDto(review.Version,[0]))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(other,HttpMethod.Post,$"{Route(otherFamily.Id)}/{id}/accept",new AcceptPdfImportDto(adjusted.Version,[0]))).StatusCode);
        var result = await api.SendAsync(owner,HttpMethod.Post,path+"/accept",new AcceptPdfImportDto(adjusted.Version,[0]));
        result.EnsureSuccessStatusCode();
        var draftId = Assert.Single((await result.Content.ReadFromJsonAsync<PdfImportDto>())!.DraftIds!);
        Assert.Equal(HttpStatusCode.Conflict,(await api.SendAsync(owner,HttpMethod.Post,path+"/accept",new AcceptPdfImportDto(adjusted.Version,[0]))).StatusCode);
        await host.InUnitAsync(async sp =>
        {
            var lesson = await sp.GetRequiredService<IRepository<Lesson,Guid>>().GetAsync(draftId);
            Assert.Equal(family.Id,lesson.FamilyId);
            Assert.Equal("Adjusted content",lesson.Draft.Content);
            Assert.Null(lesson.CurrentRevisionId);
            var source = await sp.GetRequiredService<IRepository<FileAsset,Guid>>().GetAsync(fileId);
            Assert.Equal(family.Id,source.PdfSourceFamilyId);
            Assert.Throws<Volo.Abp.BusinessException>(() => source.ReplaceReadyContent("new.pdf","other","application/pdf",".pdf",10,source.ContentHash!,owner.UserId));
            Assert.Throws<Volo.Abp.BusinessException>(() => source.MarkDeleted());
        });
    }
}
