using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using STNG.Assessments;

namespace STNG.Controllers;

[ApiController, Authorize(Policy = "ParentBearer"), Route("api/families/{familyId:guid}/assessment/attempts/{attemptId:guid}")]
public class AssessmentReviewController(IAssessmentReviewAppService reviews) : STNGController
{
    [HttpGet]
    public Task<AssessmentReview> Get(Guid familyId, Guid attemptId, CancellationToken token)
        => reviews.GetAsync(familyId, attemptId, token);

    [HttpPost("corrections")]
    public Task<AssessmentReview> Correct(Guid familyId, Guid attemptId, GradeCorrectionDto input, CancellationToken token)
        => reviews.CorrectAsync(familyId, attemptId, input, token);
}
