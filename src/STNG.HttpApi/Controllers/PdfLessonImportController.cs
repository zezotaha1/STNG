using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STNG.Lessons;
using Volo.Abp.Auditing;

namespace STNG.Controllers;

[ApiController, DisableAuditing, Authorize(Policy="ParentBearer"), Route("api/families/{familyId:guid}/library/pdf-imports")]
public class PdfLessonImportController(IPdfLessonImportAppService imports) : STNGController
{
    [HttpPost]
    public async Task<PdfImportDto> Start(Guid familyId,StartPdfImportDto input,CancellationToken token)
    {
        var operation = await imports.StartAsync(familyId,input,token);
        Response.StatusCode = Microsoft.AspNetCore.Http.StatusCodes.Status202Accepted;
        return operation;
    }
    [HttpGet("{id:guid}")]
    public Task<PdfImportDto> Get(Guid familyId,Guid id,CancellationToken token) => imports.GetAsync(familyId,id,token);
    [HttpPut("{id:guid}/sections")]
    public Task<PdfImportDto> Adjust(Guid familyId,Guid id,AdjustPdfImportDto input,CancellationToken token)
        => imports.AdjustAsync(familyId,id,input,token);
    [HttpPost("{id:guid}/accept")]
    public Task<PdfImportDto> Accept(Guid familyId,Guid id,AcceptPdfImportDto input,CancellationToken token)
        => imports.AcceptAsync(familyId,id,input,token);
}
