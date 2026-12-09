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
using STNG.FileManagement;
using STNG.Lessons;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace STNG;

public class PdfDraftFixture : AuthenticationHostFixture
{
    public SyntheticPdfProvider Provider { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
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
    public Task<IReadOnlyList<PdfLessonSection>> ProposeAsync(Stream pdf,int? count,CancellationToken token)
    {
        using var reader = new StreamReader(pdf,Encoding.ASCII,leaveOpen:true);
        Assert.Contains("/Type /Page",reader.ReadToEnd());
        Interlocked.Increment(ref Calls);
        return Task.FromResult<IReadOnlyList<PdfLessonSection>>([new("Parts","First draft",1,1),new("Halves","Second draft",1,1)]);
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
        var fileId = Guid.NewGuid();
        await host.InUnitAsync(async sp =>
        {
            var bytes = SamplePdf();
            var key = fileId.ToString("N");
            var file = new FileAsset(fileId,null,"sample.pdf",key,"files","application/pdf",".pdf",bytes.Length,owner.UserId,owner.UserId);
            file.BeginValidation();
            file.BeginProcessing("sample.pdf","application/pdf",".pdf",bytes.Length);
            file.MarkReady(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
            await sp.GetRequiredService<IFileStorage>().SaveAsync(key,new MemoryStream(bytes));
            await sp.GetRequiredService<IRepository<FileAsset,Guid>>().InsertAsync(file);
        });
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
        Assert.Equal(1,host.Provider.Calls);
        Assert.Null(review.DraftIds);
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
