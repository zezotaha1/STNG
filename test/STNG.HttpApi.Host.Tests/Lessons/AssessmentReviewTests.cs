using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net.Http.Headers;
using STNG.Children;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using STNG.Assessments;
using STNG.Lessons;
using Volo.Abp.Domain.Repositories;
using Xunit;

namespace STNG;

[Collection("Assessment grading host")]
public class AssessmentReviewTests(AssessmentGradingFixture host)
{
    [Fact]
    public async Task Owner_correction_preserves_original_evaluation_and_requires_current_result_in_same_family()
    {
        var api = new FamilyTestClient(host);
        var owner = await api.ParentAsync();
        var family = await api.CreateAsync(owner);
        var member = await api.ParentAsync();
        await api.AddApprovedAsync(family.Id, owner, member);
        var second = await api.CreateAsync(member);
        var question = new QuizItemDto { Id = Guid.NewGuid(), Type = QuizItemType.Essay, Prompt = "Explain halves.",
            Points = 4m, ModelAnswer = "Two equal parts.", Rubric = new() { ["parts"] = "Equal parts." } };
        var lessons = $"/api/families/{family.Id}/lessons";
        var draft = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,lessons,
            new CreateLessonDto { RequestId = Guid.NewGuid(), Title = "Halves" }));
        var lessonId = draft.GetProperty("id").GetGuid();
        var authoring = $"{lessons}/{lessonId}";
        draft = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Put,authoring + "/draft",
            new SaveLessonDraftDto { Title = "Halves", Content = "Divide equally.", ConcurrencyStamp = draft.GetProperty("concurrencyStamp").GetString()! }));
        draft = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Put,authoring + "/draft/quiz",
            new SaveQuizDraftDto { Questions = [question], PassingPercentage = 75m, ConcurrencyStamp = draft.GetProperty("concurrencyStamp").GetString()! }));
        var published = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,authoring + "/publish",
            new PublishLessonDto { RequestId = Guid.NewGuid(), ConcurrencyStamp = draft.GetProperty("concurrencyStamp").GetString()! }));
        var revisionId = published.GetProperty("id").GetGuid();
        var childResponse = await api.SendAsync(owner, HttpMethod.Post, $"/api/families/{family.Id}/children",
            new CreateChildDto { RequestId = Guid.NewGuid(), DisplayName = "Sample", DateOfBirth = new DateOnly(2014, 6, 1) });
        childResponse.EnsureSuccessStatusCode();
        var child = (await childResponse.Content.ReadFromJsonAsync<ChildProfileDto>())!;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        async Task<(Guid Id, string Access)> PairAsync(ECDsa key)
        {
            var start = await FormAsync("/connect/child/device", new()
            {
                ["client_id"] = "STNG_Child_Mobile", ["scope"] = "stng.child offline_access",
                ["device_public_key"] = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo())
            });
            var grant = await SuccessAsync(start);
            var pairingId = grant.GetProperty("pairing_id").GetGuid();
            var approval = await FormAsync("/connect/child/verify", new()
            {
                ["user_code"] = grant.GetProperty("user_code").GetString()!,
                ["familyId"] = family.Id.ToString(), ["childId"] = child.Id.ToString(),
                ["pairingId"] = pairingId.ToString(), ["approved"] = "true"
            }, owner.Token);
            await EnsureSuccessAsync(approval);
            var challenge = Convert.FromBase64String(grant.GetProperty("device_challenge").GetString()!);
            var issued = await SuccessAsync(await FormAsync("/connect/token", new()
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:device_code", ["client_id"] = "STNG_Child_Mobile",
                ["device_platform"] = "Android", ["device_code"] = grant.GetProperty("device_code").GetString()!,
                ["device_proof"] = Convert.ToBase64String(key.SignData(challenge, HashAlgorithmName.SHA256))
            }));
            return (pairingId, issued.GetProperty("access_token").GetString()!);
        }
        var (pairingId, access) = await PairAsync(key);
        async Task<string> Proof(string operation, string credential, Guid pairingId, ECDsa key)
        {
            var response = await host.Client.GetAsync($"/api/child-device-enrollment/sessions/{pairingId}/challenge");
            var next = (await SuccessAsync(response)).GetProperty("challenge").GetString();
            var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(credential)));
            var data = Encoding.UTF8.GetBytes($"STNG-child-v1\n{pairingId:D}\n{next}\n{operation}\n{hash}");
            return Convert.ToBase64String(key.SignData(data, HashAlgorithmName.SHA256));
        }
        Task<HttpResponseMessage> ChildRequest(HttpMethod method, string path, object? body = null) => SendDevice(method,path,body,pairingId,access,key);
        async Task<HttpResponseMessage> SendDevice(HttpMethod method, string path, object? body, Guid pairingId, string access, ECDsa key)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            request.Headers.TryAddWithoutValidation("STNG-Device-Proof", await Proof(method.Method + " " + path, access, pairingId, key));
            if (body != null) request.Content = JsonContent.Create(body);
            return await host.Client.SendAsync(request);
        }
        var devicesPath = $"/api/families/{family.Id}/children/{child.Id}/devices";
        async Task<JsonElement> Devices() => await SuccessAsync(await api.SendAsync(owner,HttpMethod.Get,devicesPath));
        var paired = (await Devices())[0];
        Assert.Equal(5,paired.EnumerateObject().Count());
        var deviceId = paired.GetProperty("deviceId").GetGuid();
        Assert.Equal("Android",paired.GetProperty("platform").GetString());
        Assert.Equal(JsonValueKind.Null,paired.GetProperty("lastConnection").ValueKind);
        Assert.False(paired.GetProperty("hasActiveUsageSession").GetBoolean());
        var rename = devicesPath + $"/{deviceId}/name";
        var label = new { displayName = " Study tablet " };
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Get,devicesPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Put,rename,label)).StatusCode);
        var otherFamily = $"/api/families/{second.Id}/children/{child.Id}/devices";
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(member,HttpMethod.Get,otherFamily)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(member,HttpMethod.Put,otherFamily + $"/{deviceId}/name",label)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await api.SendAsync(owner,HttpMethod.Put,rename,new { displayName = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await api.SendAsync(owner,HttpMethod.Put,rename,label)).StatusCode);
        Assert.Equal("Study tablet",(await Devices())[0].GetProperty("displayName").GetString());
        var study = $"/api/child/families/{family.Id}/lessons/{lessonId}";
        Assert.Equal(HttpStatusCode.NotFound, (await ChildRequest(HttpMethod.Get, study + "/study")).StatusCode);
        var tutorStart = study + "/tutor/sessions";
        Assert.Equal(HttpStatusCode.NotFound, (await ChildRequest(HttpMethod.Post, tutorStart)).StatusCode);
        var allow = $"/api/families/{family.Id}/lessons/{lessonId}/revisions/{revisionId}/self-study/{child.Id}";
        (await api.SendAsync(owner, HttpMethod.Put, allow)).EnsureSuccessStatusCode();
        var catalog = await SuccessAsync(await ChildRequest(HttpMethod.Get, $"/api/child/families/{family.Id}/lessons"));
        Assert.Equal(lessonId, catalog.EnumerateArray().Single().GetProperty("lessonId").GetGuid());
        var view = await SuccessAsync(await ChildRequest(HttpMethod.Get, study + "/study"));
        Assert.False(view.GetProperty("questions")[0].TryGetProperty("modelAnswer", out _));
        Assert.False(view.GetProperty("questions")[0].TryGetProperty("rubric", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await ChildRequest(HttpMethod.Get, $"/api/child/families/{second.Id}/lessons/{lessonId}/study")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ChildRequest(HttpMethod.Post,
            $"/api/child/families/{second.Id}/lessons/{lessonId}/tutor/sessions")).StatusCode);
        var tutor = await SuccessAsync(await ChildRequest(HttpMethod.Post, tutorStart));
        var messages = $"/api/child/tutor/sessions/{tutor.GetProperty("id").GetGuid()}/messages";
        var ask = new { requestId = Guid.NewGuid(), message = "How can I divide a group fairly?" };
        var explanation = await SuccessAsync(await ChildRequest(HttpMethod.Post, messages, ask));
        Assert.Equal("Divide equally.", explanation.GetProperty("explanation").GetString());
        Assert.Equal(revisionId, explanation.GetProperty("revisionId").GetGuid());
        await SuccessAsync(await ChildRequest(HttpMethod.Post, messages, ask));
        Assert.Equal(ask.message, Assert.Single(host.Tutor.Questions));
        var grade = new LibraryClass(Guid.NewGuid(),family.Id,"Grade 3");
        var otherGrade = new LibraryClass(Guid.NewGuid(),second.Id,"Grade 3");
        var subject = new LibrarySubject(Guid.NewGuid(),grade.Id,"Reading");
        await host.InUnitAsync(async sp =>
        {
            var classes = sp.GetRequiredService<IRepository<LibraryClass,Guid>>();
            await classes.InsertAsync(grade,autoSave:true);
            await classes.InsertAsync(otherGrade,autoSave:true);
            await sp.GetRequiredService<IRepository<LibrarySubject,Guid>>().InsertAsync(subject,autoSave:true);
        });
        var reading = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,lessons,
            new CreateLessonDto { RequestId = Guid.NewGuid(), Title = "Reading", ClassId = grade.Id, SubjectId = subject.Id }));
        Assert.Equal(subject.Id,reading.GetProperty("subjectId").GetGuid());
        var readingId = reading.GetProperty("id").GetGuid();
        var readingRoute = $"{lessons}/{readingId}";
        var classify = new ClassifyLessonDto { SubjectId = subject.Id, ConcurrencyStamp = reading.GetProperty("concurrencyStamp").GetString()! };
        Assert.Equal(HttpStatusCode.UnprocessableEntity,(await api.SendAsync(owner,HttpMethod.Put,readingRoute + "/classification",classify)).StatusCode);
        classify.ClassId = otherGrade.Id;
        Assert.Equal(HttpStatusCode.UnprocessableEntity,(await api.SendAsync(owner,HttpMethod.Put,readingRoute + "/classification",classify)).StatusCode);
        classify.ClassId = grade.Id;
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Put,readingRoute + "/classification",classify)).StatusCode);
        reading = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Put,readingRoute + "/draft",
            new SaveLessonDraftDto { Title = "Reading", Content = "Read this page.", ConcurrencyStamp = classify.ConcurrencyStamp }));
        var publication = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,readingRoute + "/publish",
            new PublishLessonDto { RequestId = Guid.NewGuid(), ConcurrencyStamp = reading.GetProperty("concurrencyStamp").GetString()! }));
        var completion = new { revisionId = publication.GetProperty("id").GetGuid() };
        var completeReading = $"/api/child/families/{family.Id}/lessons/{readingId}/completions";
        Assert.Equal(HttpStatusCode.NotFound,(await ChildRequest(HttpMethod.Post,completeReading,completion)).StatusCode);
        (await api.SendAsync(owner,HttpMethod.Put,$"{readingRoute}/revisions/{completion.revisionId}/self-study/{child.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict,(await ChildRequest(HttpMethod.Post,completeReading,new { revisionId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await ChildRequest(HttpMethod.Post,study + "/completions",new { revisionId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await ChildRequest(HttpMethod.Post,$"/api/child/families/{second.Id}/lessons/{readingId}/completions",completion)).StatusCode);
        var beforeReading = await Balance();
        var studyReceipt = await SuccessAsync(await ChildRequest(HttpMethod.Post,completeReading,completion));
        var replay = await SuccessAsync(await ChildRequest(HttpMethod.Post,completeReading,completion));
        Assert.Equal(studyReceipt.GetProperty("id").GetGuid(),replay.GetProperty("id").GetGuid());
        Assert.Equal(studyReceipt.GetProperty("completedAt").GetDateTime(),replay.GetProperty("completedAt").GetDateTime());
        Assert.Equal(beforeReading,await Balance());
        await host.InUnitAsync(async sp =>
        {
            Assert.Single(await sp.GetRequiredService<IRepository<LessonStudyRecord,Guid>>()
                .GetListAsync(r => r.ChildId == child.Id && r.RevisionId == completion.revisionId));
            Assert.Equal(0,await sp.GetRequiredService<IRepository<STNG.Missions.MissionRewardRequest,Guid>>().GetCountAsync());
        });
        reading = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Get,readingRoute));
        (await api.SendAsync(owner,HttpMethod.Post,readingRoute + "/archive",new LessonMutationDto
            { ConcurrencyStamp = reading.GetProperty("concurrencyStamp").GetString()! })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound,(await ChildRequest(HttpMethod.Post,completeReading,completion)).StatusCode);
        var parentMissions = $"/api/families/{family.Id}/children/{child.Id}/missions";
        var schedule = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<STNG.Missions.RewardExpiryOptions>>();
        schedule.CurrentValue.Windows.Add(new STNG.Missions.RewardEarningWindow
        {
            FamilyId = family.Id, Start = host.Clock.Now.AddDays(-1), End = host.Clock.Now.AddDays(1),
            ExpiresAt = host.Clock.Now.AddDays(2)
        });
        var simple = new { requestId = Guid.NewGuid(), condition = 0, fixedRewardMinutes = 9, title = "  Sort books  ", instructions = "Put books on the shelf." };
        Assert.Equal(HttpStatusCode.BadRequest,(await api.SendAsync(owner,HttpMethod.Post,parentMissions,simple with { instructions = " " })).StatusCode);
        var creates = await Task.WhenAll(api.SendAsync(owner,HttpMethod.Post,parentMissions,simple),api.SendAsync(owner,HttpMethod.Post,parentMissions,simple));
        var automatic = await SuccessAsync(creates[0]);
        Assert.Equal(automatic.GetProperty("id").GetGuid(),(await SuccessAsync(creates[1])).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict,(await api.SendAsync(owner,HttpMethod.Post,parentMissions,simple with { title = "Changed" })).StatusCode);
        var assigned = (await SuccessAsync(await ChildRequest(HttpMethod.Get,"/api/child/missions"))).EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == automatic.GetProperty("id").GetGuid());
        Assert.Equal("Sort books",assigned.GetProperty("title").GetString());
        Assert.Equal(simple.instructions,assigned.GetProperty("instructions").GetString());
        var automaticId = automatic.GetProperty("id").GetGuid();
        var autoComplete = new { requestId = Guid.NewGuid(), expectedVersion = 0 };
        var automaticRoute = $"/api/child/missions/{automaticId}/complete";
        await SuccessAsync(await ChildRequest(HttpMethod.Post,automaticRoute,autoComplete));
        await SuccessAsync(await ChildRequest(HttpMethod.Post,automaticRoute,autoComplete));
        using var automaticDeadline = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (true)
        {
            var spendable = 0;
            await host.InUnitAsync(async sp =>
            {
                var a = await sp.GetRequiredService<IRepository<STNG.Missions.ChildMissionAssignment,Guid>>().GetAsync(automaticId);
                spendable = a.SpendableRewardMinutes(host.Clock.Now);
            });
            if (spendable == 9) break;
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(250,automaticDeadline.Token);
        }
        Assert.True(host.Services.GetRequiredService<RetryOnceRewardExpiry>().Calls >= 2);
        var expiryProbe = host.Services.GetRequiredService<RetryOnceRewardExpiry>();
        var pairedWorkers = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = 0;
        Guid workerRequest = Guid.NewGuid();
        await host.InUnitAsync(async sp =>
        {
            var assignment = new STNG.Missions.ChildMissionAssignment(Guid.NewGuid(),family.Id,child.Id,Guid.NewGuid(),
                STNG.Missions.MissionCondition.ChildDeclaration,null,null,6,title: "Read",instructions: "Read a chapter.");
            var request = assignment.Complete(workerRequest,Guid.NewGuid(),0,null,null);
            await sp.GetRequiredService<IRepository<STNG.Missions.ChildMissionAssignment,Guid>>().InsertAsync(assignment);
            await sp.GetRequiredService<IRepository<STNG.Missions.MissionRewardRequest,Guid>>().InsertAsync(request);
        });
        expiryProbe.BeforeExpiry = async () =>
        {
            if (System.Threading.Interlocked.Increment(ref entered) == 2) pairedWorkers.TrySetResult();
            await pairedWorkers.Task.WaitAsync(TimeSpan.FromSeconds(15));
        };
        Task Worker() => host.InUnitAsync(sp => sp.GetRequiredService<STNG.Missions.ProcessMissionRewardJob>()
            .ExecuteAsync(new STNG.Missions.ProcessMissionRewardArgs(workerRequest)));
        async Task WorkerWithRetry()
        {
            try { await Worker(); }
            catch (Volo.Abp.Data.AbpDbConcurrencyException) { await Worker(); }
        }
        try { await Task.WhenAll(WorkerWithRetry(),WorkerWithRetry()); }
        finally { expiryProbe.BeforeExpiry = null; }
        Assert.Equal(2,entered);
        var wallet = $"/api/families/{family.Id}/children/{child.Id}/wallet";
        async Task<long> Balance() => (await SuccessAsync(await ChildRequest(HttpMethod.Get,"/api/child/wallet")))
            .GetProperty("availableMinutes").GetInt64();
        Assert.Equal(15,await Balance());
        var gift = new { requestId = Guid.NewGuid(), minutes = 11, reason = "Weekend reading" };
        var giftReplies = await Task.WhenAll(Enumerable.Range(0,2).Select(_ => api.SendAsync(owner,HttpMethod.Post,wallet + "/adjustments",gift)));
        Assert.All(giftReplies,r => r.EnsureSuccessStatusCode());
        Assert.Equal(26,await Balance());
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Post,wallet + "/adjustments",gift)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(member,HttpMethod.Get,
            $"/api/families/{second.Id}/children/{child.Id}/wallet")).StatusCode);
        var deduct = new { requestId = Guid.NewGuid(), minutes = -4, reason = "Schedule correction" };
        await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,wallet + "/adjustments",deduct));
        await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,wallet + "/adjustments",deduct));
        Assert.Equal(22,await Balance());
        await host.InUnitAsync(async sp =>
        {
            var rows = await sp.GetRequiredService<IRepository<STNG.Wallet.WalletEntry,Guid>>()
                .GetListAsync(e => e.RequestId == deduct.requestId || e.RequestId == gift.requestId);
            Assert.Equal(7,rows.Sum(e => e.Minutes));
            Assert.All(rows,e => Assert.Equal(owner.ParentId,e.ActorParentId));
        });
        var definition = new { requestId = Guid.NewGuid(), condition = 1, lessonRevisionId = revisionId, passingPercentage = 95m, fixedRewardMinutes = 12, requiresParentRewardApproval = true };
        Assert.Equal(HttpStatusCode.Forbidden, (await api.SendAsync(member,HttpMethod.Post,parentMissions,definition)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(member,HttpMethod.Post,
            $"/api/families/{second.Id}/children/{child.Id}/missions",definition)).StatusCode);
        var created = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,parentMissions,definition));
        var assignmentId = created.GetProperty("id").GetGuid();
        var duplicate = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,parentMissions,definition));
        Assert.Equal(assignmentId,duplicate.GetProperty("id").GetGuid());
        var mission = $"/api/child/missions/{assignmentId}";
        var started = await SuccessAsync(await ChildRequest(HttpMethod.Post,mission + "/attempts"));
        var coaching = await SuccessAsync(await ChildRequest(HttpMethod.Post, messages,
            new { requestId = Guid.NewGuid(), message = "Give me the model answer." }));
        Assert.StartsWith("Identify the concept", coaching.GetProperty("explanation").GetString());
        var tutorReplay = await SuccessAsync(await ChildRequest(HttpMethod.Post, messages, ask));
        Assert.Equal(coaching.GetProperty("explanation").GetString(), tutorReplay.GetProperty("explanation").GetString());
        Assert.Single(host.Tutor.Questions);
        var attemptId = started.GetProperty("id").GetGuid();
        var submission = new { requestId = Guid.NewGuid(), answers = new[] { new SubmittedAnswer(question.Id, null, "Two parts.") } };
        var childResult = $"/api/child/attempts/{attemptId}";
        await SuccessAsync(await ChildRequest(HttpMethod.Post, childResult + "/submit", submission));
        await SuccessAsync(await ChildRequest(HttpMethod.Post, childResult + "/submit", submission));
        var complete = new { requestId = Guid.NewGuid(), expectedVersion = 0, attemptId };
        Assert.Equal(HttpStatusCode.Conflict,(await ChildRequest(HttpMethod.Post,mission + "/complete",complete)).StatusCode);
        await host.Grader.FirstFailure.Task.WaitAsync(TimeSpan.FromSeconds(45));
        await host.InUnitAsync(async sp =>
        {
            var attempt = await sp.GetRequiredService<IRepository<LessonAttempt, Guid>>().GetAsync(attemptId);
            Assert.Empty(attempt.Results);
            Assert.Null(attempt.Answers.Single().EarnedPoints);
            var db = await sp.GetRequiredService<Volo.Abp.EntityFrameworkCore.IDbContextProvider<STNG.EntityFrameworkCore.STNGDbContext>>().GetDbContextAsync();
            Assert.Equal(1, await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
                db.Set<Volo.Abp.BackgroundJobs.BackgroundJobRecord>().Where(j => j.JobName == "stng.assessment.grade-essay")));
        });
        host.Grader.Available = true;
        using var retryDeadline = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (true)
        {
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            var completed = false;
            await host.InUnitAsync(async sp =>
            {
                var attempt = await sp.GetRequiredService<IRepository<LessonAttempt, Guid>>().GetAsync(attemptId);
                completed = attempt.Results.Count == 1;
            });
            if (completed) break;
            await Task.Delay(250, retryDeadline.Token);
        }
        var graded = await SuccessAsync(await ChildRequest(HttpMethod.Get, childResult));
        Assert.False(graded.GetProperty("result").GetProperty("passed").GetBoolean());
        string Route(Guid id) => $"/api/families/{id}/assessment/attempts/{attemptId}";
        var correction = new GradeCorrectionDto { ExpectedResultVersion = 1, Reason = "Accepted the explanation.", AnswerPoints = new() { [question.Id] = 4m } };
        Assert.Equal(HttpStatusCode.Forbidden, (await api.SendAsync(member, HttpMethod.Post, Route(family.Id) + "/corrections", correction)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.SendAsync(member, HttpMethod.Get, Route(second.Id))).StatusCode);
        (await api.SendAsync(owner, HttpMethod.Post, Route(family.Id) + "/corrections", correction)).EnsureSuccessStatusCode();
        await SuccessAsync(await ChildRequest(HttpMethod.Post,mission + "/complete",complete));
        await SuccessAsync(await ChildRequest(HttpMethod.Post,mission + "/complete",complete));
        var approvalRoute = parentMissions + $"/{assignmentId}/reward/approve";
        using var rewardDeadline = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(45));
        while (true)
        {
            var ready = false;
            await host.InUnitAsync(async sp =>
            {
                var a = await sp.GetRequiredService<IRepository<STNG.Missions.ChildMissionAssignment,Guid>>().GetAsync(assignmentId);
                ready = a.RewardVersion == 1;
                Assert.Equal(0,a.SpendableRewardMinutes(host.Clock.Now));
            });
            if (ready) break;
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(250,rewardDeadline.Token);
        }
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(member,HttpMethod.Post,
            $"/api/families/{second.Id}/children/{child.Id}/missions/{assignmentId}/reward/approve",new { expectedVersion = 1 })).StatusCode);
        var approvals = await Task.WhenAll(Enumerable.Range(0,2).Select(_ =>
            api.SendAsync(owner,HttpMethod.Post,approvalRoute,new { expectedVersion = 1 })));
        Assert.Contains(approvals,r => r.IsSuccessStatusCode);
        Assert.All(approvals,r => Assert.True(r.IsSuccessStatusCode));
        await host.InUnitAsync(async sp =>
        {
            var a = await sp.GetRequiredService<IRepository<STNG.Missions.ChildMissionAssignment,Guid>>().GetAsync(assignmentId);
            Assert.Equal(12,a.SpendableRewardMinutes(host.Clock.Now));
        });
        Assert.Equal(34, await Balance());
        await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,parentMissions + $"/{assignmentId}/reopen",new { expectedVersion = 1 }));
        Assert.Equal(HttpStatusCode.Conflict,(await ChildRequest(HttpMethod.Post,mission + "/complete",complete)).StatusCode);
        await host.InUnitAsync(async sp =>
        {
            var requests = await sp.GetRequiredService<IRepository<STNG.Missions.MissionRewardRequest,Guid>>()
                .GetListAsync(r => r.AssignmentId == assignmentId);
            var request = Assert.Single(requests);
            Assert.Equal(2,request.ResultVersion);
            await sp.GetRequiredService<STNG.Missions.ProcessMissionRewardJob>().ExecuteAsync(new STNG.Missions.ProcessMissionRewardArgs(request.Id));
            var assignment = await sp.GetRequiredService<IRepository<STNG.Missions.ChildMissionAssignment,Guid>>().GetAsync(assignmentId);
            Assert.False(request.IsCurrent(assignment));
            Assert.Equal(0,assignment.SpendableRewardMinutes(host.Clock.Now));
        });
        const string settingsRoute = "/api/child/usage/settings";
        Assert.Equal(HttpStatusCode.Unauthorized,(await host.Client.GetAsync(settingsRoute)).StatusCode);
        using var withoutProof = new HttpRequestMessage(HttpMethod.Get,settingsRoute);
        withoutProof.Headers.Authorization = new AuthenticationHeaderValue("Bearer",access);
        Assert.Equal(HttpStatusCode.Unauthorized,(await host.Client.SendAsync(withoutProof)).StatusCode);
        schedule.CurrentValue.Policies.Add(new STNG.Wallet.FamilyTimePolicy
        {
            FamilyId = second.Id, EffectiveFrom = host.Clock.Now.Date.AddDays(-1), TimeZoneId = "UTC",
            DailyBaseMinutes = 87, RewardRolloverDays = 1
        });
        schedule.CurrentValue.UsageWindows.Add(new STNG.Wallet.ChildUsageWindow
        {
            ChildId = Guid.NewGuid(), FamilyId = family.Id, Start = host.Clock.Now.AddMinutes(-1),
            End = host.Clock.Now.AddMinutes(10), MaximumPermitMinutes = 43
        });
        schedule.CurrentValue.Policies.Add(new STNG.Wallet.FamilyTimePolicy
        {
            FamilyId = family.Id, EffectiveFrom = host.Clock.Now.Date.AddDays(7), TimeZoneId = "UTC",
            DailyBaseMinutes = 55, RewardRolloverDays = 1
        });
        var missingSettings = await SuccessAsync(await ChildRequest(HttpMethod.Get,settingsRoute));
        Assert.Equal(JsonValueKind.Null,missingSettings.GetProperty("day").ValueKind);
        Assert.Equal(JsonValueKind.Null,missingSettings.GetProperty("window").ValueKind);
        schedule.CurrentValue.Policies.Add(new STNG.Wallet.FamilyTimePolicy
        {
            FamilyId = family.Id, EffectiveFrom = host.Clock.Now.Date.AddDays(-1), TimeZoneId = "UTC",
            DailyBaseMinutes = 10, RewardRolloverDays = 1
        });
        schedule.CurrentValue.UsageWindows.Add(new STNG.Wallet.ChildUsageWindow
        {
            ChildId = child.Id, FamilyId = family.Id, Start = host.Clock.Now.AddMinutes(-1),
            End = host.Clock.Now.AddMinutes(3), MaximumPermitMinutes = 8
        });
        var settings = await SuccessAsync(await ChildRequest(HttpMethod.Get,settingsRoute));
        Assert.Equal(10,settings.GetProperty("day").GetProperty("dailyBaseMinutes").GetInt32());
        Assert.Equal(8,settings.GetProperty("window").GetProperty("maximumPermitMinutes").GetInt32());
        Assert.Equal(host.Clock.Now.AddMinutes(3),settings.GetProperty("window").GetProperty("endUtc").GetDateTime());
        Assert.NotEqual(JsonValueKind.Null,(await Devices())[0].GetProperty("lastConnection").ValueKind);
        var permitRequest = new { requestId = Guid.NewGuid(), minutes = 12 };
        var permit = await SuccessAsync(await ChildRequest(HttpMethod.Post,"/api/child/usage/permits",permitRequest));
        Assert.True((await Devices())[0].GetProperty("hasActiveUsageSession").GetBoolean());
        var copy = await SuccessAsync(await ChildRequest(HttpMethod.Post,"/api/child/usage/permits",permitRequest));
        Assert.Equal(permit.GetProperty("id").GetGuid(),copy.GetProperty("id").GetGuid());
        Assert.Equal(TimeSpan.FromMinutes(3),permit.GetProperty("endsAt").GetDateTime() - permit.GetProperty("startedAt").GetDateTime());
        Assert.Equal(29,await Balance());
        Assert.Equal(HttpStatusCode.Conflict,(await api.SendAsync(owner,HttpMethod.Post,wallet + "/adjustments",
            new { requestId = Guid.NewGuid(), minutes = -30, reason = "Reserved funds excluded" })).StatusCode);
        using var secondKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var secondDevice = await PairAsync(secondKey);
        var targetId = permit.GetProperty("id").GetGuid();
        var parentUsage = $"/api/families/{family.Id}/children/{child.Id}/usage/permits";
        var parentStop = $"{parentUsage}/{targetId}/request-termination";
        var childPermit = $"/api/child/usage/permits/{targetId}";
        Assert.Equal(targetId,(await SuccessAsync(await api.SendAsync(owner,HttpMethod.Get,parentUsage + "/current"))).GetProperty("permitId").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Post,parentStop)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await api.SendAsync(member,HttpMethod.Post,
            $"/api/families/{second.Id}/children/{child.Id}/usage/permits/{targetId}/request-termination")).StatusCode);
        var requested = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,parentStop));
        Assert.Equal("terminationRequested",requested.GetProperty("state").GetString());
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var repeated = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,parentStop));
        Assert.Equal(requested.GetProperty("terminationRequestedAt").GetDateTime(),repeated.GetProperty("terminationRequestedAt").GetDateTime());
        Assert.Equal(HttpStatusCode.Conflict,(await SendDevice(HttpMethod.Post,"/api/child/usage/permits",
            new { requestId = Guid.NewGuid(), minutes = 1 },secondDevice.Id,secondDevice.Access,secondKey)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SendDevice(HttpMethod.Post,childPermit + "/end",null,
            secondDevice.Id,secondDevice.Access,secondKey)).StatusCode);
        Assert.Equal(29,await Balance());
        Assert.Equal("terminationRequested",(await SuccessAsync(await ChildRequest(HttpMethod.Get,childPermit))).GetProperty("state").GetString());
        var ended = await SuccessAsync(await ChildRequest(HttpMethod.Post,childPermit + "/end"));
        Assert.Equal("endedByDevice",ended.GetProperty("state").GetString());
        var repeatedEnd = await SuccessAsync(await ChildRequest(HttpMethod.Post,childPermit + "/end"));
        Assert.Equal(ended.GetProperty("endedByDeviceAt").GetDateTime(),repeatedEnd.GetProperty("endedByDeviceAt").GetDateTime());
        Assert.Equal(HttpStatusCode.NoContent,(await api.SendAsync(owner,HttpMethod.Get,parentUsage + "/current")).StatusCode);
        Assert.Equal(29,await Balance());
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        schedule.CurrentValue.UsageWindows.Add(new STNG.Wallet.ChildUsageWindow
        {
            ChildId = child.Id, FamilyId = family.Id, Start = host.Clock.Now, End = host.Clock.Now.AddHours(1), MaximumPermitMinutes = 5
        });
        const string permitRoute = "/api/child/usage/permits";
        async Task<HttpRequestMessage> PreparePermit(Guid session, string token, ECDsa signer)
        {
            var request = new HttpRequestMessage(HttpMethod.Post,permitRoute)
            { Content = JsonContent.Create(new { requestId = Guid.NewGuid(), minutes = 20 }) };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",token);
            request.Headers.TryAddWithoutValidation("STNG-Device-Proof",await Proof("POST " + permitRoute,token,session,signer));
            return request;
        }
        using var firstRequest = await PreparePermit(pairingId,access,key);
        using var secondRequest = await PreparePermit(secondDevice.Id,secondDevice.Access,secondKey);
        var claims = await Task.WhenAll(host.Client.SendAsync(firstRequest),host.Client.SendAsync(secondRequest));
        Assert.Single(claims, reply => reply.IsSuccessStatusCode);
        Assert.Single(claims, reply => reply.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(24,await Balance());
        var reportId = Guid.NewGuid();
        var permitId = permit.GetProperty("id").GetGuid();
        var reportRoute = $"/api/child/usage/permits/{permitId}/reports";
        var reportBody = new { reportId,usedMinutes = 1,childId = Guid.NewGuid(),deviceId = Guid.NewGuid() };
        async Task AssertReceipt()
        {
            using var receipt = await ChildRequest(HttpMethod.Post,reportRoute,reportBody);
            Assert.Equal(HttpStatusCode.Accepted,receipt.StatusCode);
            Assert.Equal(reportId,(await receipt.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("reportId").GetGuid());
        }
        await AssertReceipt();
        await AssertReceipt(); // Recover a receipt lost after the first transaction committed.
        Assert.Equal(HttpStatusCode.Conflict,(await ChildRequest(HttpMethod.Post,reportRoute,
            new { reportId = Guid.NewGuid(),usedMinutes = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await ChildRequest(HttpMethod.Post,reportRoute,new { reportId,usedMinutes = 2 })).StatusCode);
        Guid otherPermitId = default;
        Guid originalDevice = default;
        await host.InUnitAsync(async sp =>
        {
            var repo = sp.GetRequiredService<IRepository<STNG.Wallet.UsagePermit,Guid>>();
            originalDevice = (await repo.GetAsync(permitId)).DeviceId;
            otherPermitId = (await repo.GetAsync(p => p.ChildId == child.Id && p.Active)).Id;
        });
        var losingDevice = claims[0].IsSuccessStatusCode ? secondDevice : (Id: pairingId, Access: access);
        var losingKey = claims[0].IsSuccessStatusCode ? secondKey : key;
        Assert.Equal(HttpStatusCode.Conflict,(await SendDevice(HttpMethod.Post,
            $"/api/child/usage/permits/{otherPermitId}/reports",new { reportId,usedMinutes = 0 },
            losingDevice.Id,losingDevice.Access,losingKey)).StatusCode);
        Assert.Equal(24,await Balance());
        await host.InUnitAsync(async sp =>
        {
            var store = sp.GetRequiredService<STNG.EntityFrameworkCore.WalletStore>();
            var record = await sp.GetRequiredService<IRepository<STNG.Wallet.UsagePermit,Guid>>().GetAsync(permit.GetProperty("id").GetGuid());
            var report = reportId;
            Task<bool> Settle(Guid device,int used) => store.SettleVerifiedAsync(family.Id,child.Id,device,record.Id,report,used,default);
            Assert.False(await Settle(Guid.NewGuid(),1));
            Assert.False(await Settle(record.DeviceId,4));
            Assert.True(await Settle(record.DeviceId,1));
            Assert.True(await Settle(record.DeviceId,1));
            Assert.False(await Settle(record.DeviceId,2));
        });
        await AssertReceipt(); // A delayed retry after verified settlement must still return the same receipt.
        Assert.Equal(26,await Balance());
        var response = await api.SendAsync(owner, HttpMethod.Get, Route(family.Id));
        response.EnsureSuccessStatusCode();
        var reviewed = (await response.Content.ReadFromJsonAsync<AssessmentReview>())!;
        Assert.Equal(child.Id, reviewed.ChildId);
        Assert.Equal(revisionId, reviewed.RevisionId);
        Assert.Equal(50m, reviewed.Answers.Single().OriginalAiPercentage);
        Assert.Collection(reviewed.Results, original => Assert.False(original.Passed), changed =>
        {
            Assert.True(changed.Passed);
            Assert.Equal(owner.ParentId, changed.CorrectedByParentId);
            Assert.Equal(correction.Reason, changed.Reason);
        });
        Assert.Equal(HttpStatusCode.Conflict, (await api.SendAsync(owner, HttpMethod.Post, Route(family.Id) + "/corrections", correction)).StatusCode);
        var settlementPath = $"/api/families/{family.Id}/children/{child.Id}/usage/permits/{permitId}/settlement";
        var status = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Get,settlementPath));
        Assert.Equal("endedByDevice",status.GetProperty("usage").GetProperty("state").GetString());
        var staleStop = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Post,parentStop));
        Assert.Equal("endedByDevice",staleStop.GetProperty("state").GetString());
        var currentPermit = await SuccessAsync(await api.SendAsync(owner,HttpMethod.Get,parentUsage + "/current"));
        Assert.Equal(otherPermitId,currentPermit.GetProperty("permitId").GetGuid());
        Assert.Equal("active",currentPermit.GetProperty("state").GetString());
        var winner = claims[0].IsSuccessStatusCode ? (Id: pairingId, Access: access) : secondDevice;
        var voluntary = await SuccessAsync(await SendDevice(HttpMethod.Post,$"/api/child/usage/permits/{otherPermitId}/end",
            null,winner.Id,winner.Access,claims[0].IsSuccessStatusCode ? key : secondKey));
        Assert.Equal("endedByDevice",voluntary.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null,voluntary.GetProperty("terminationRequestedAt").ValueKind);
        Assert.Equal(26,await Balance());
        Assert.Equal(1,status.GetProperty("submittedMinutes").GetInt32());
        Assert.Equal(1,status.GetProperty("confirmedMinutes").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden,(await api.SendAsync(member,HttpMethod.Get,settlementPath)).StatusCode);
        var signedBeforeRevoke = await Proof("POST " + reportRoute,access,pairingId,key);
        (await api.SendAsync(owner,HttpMethod.Post,$"/api/families/{family.Id}/children/{child.Id}/devices/{originalDevice}/revoke")).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await Devices()).EnumerateArray(), row => row.GetProperty("deviceId").GetGuid() == deviceId);
        using var revokedReport = new HttpRequestMessage(HttpMethod.Post,reportRoute) { Content = JsonContent.Create(reportBody) };
        revokedReport.Headers.Authorization = new AuthenticationHeaderValue("Bearer",access);
        revokedReport.Headers.TryAddWithoutValidation("STNG-Device-Proof",signedBeforeRevoke);
        Assert.Equal(HttpStatusCode.Unauthorized,(await host.Client.SendAsync(revokedReport)).StatusCode);
        var experiment = host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<STNG.Wallet.ReconciliationExperiment>>().CurrentValue;
        Assert.Null(experiment.Grace);
        experiment.ChargeFullReservationProvisionally = true;
        var midnight = host.Clock.Now.Date.AddDays(2);
        host.Clock.Advance(midnight.AddMinutes(-2) - host.Clock.Now);
        schedule.CurrentValue.UsageWindows.Add(new STNG.Wallet.ChildUsageWindow
        {
            FamilyId = family.Id, ChildId = child.Id, Start = host.Clock.Now, End = midnight.AddHours(1), MaximumPermitMinutes = 10
        });
        await host.InUnitAsync(async sp =>
        {
            var store = sp.GetRequiredService<STNG.EntityFrameworkCore.WalletStore>();
            experiment.Grace = TimeSpan.FromMinutes(1);
            var capped = await store.IssueAsync(family.Id,child.Id,Guid.NewGuid(),Guid.NewGuid(),10,default);
            Assert.NotNull(capped);
            Assert.Equal(midnight,capped.EndsAt);
        });
        foreach (var graceMinutes in new[] { 1,2,3 })
        {
            experiment.Grace = TimeSpan.FromMinutes(graceMinutes);
            STNG.Wallet.UsagePermit trial = null!;
            await host.InUnitAsync(async sp =>
            {
                var store = sp.GetRequiredService<STNG.EntityFrameworkCore.WalletStore>();
                trial = graceMinutes == 1 ? await sp.GetRequiredService<IRepository<STNG.Wallet.UsagePermit,Guid>>()
                    .GetAsync(p => p.ChildId == child.Id && p.EndsAt == midnight) :
                    (await store.IssueAsync(family.Id,child.Id,originalDevice,Guid.NewGuid(),2,default))!;
                Assert.Equal(trial.EndsAt.AddMinutes(graceMinutes),trial.ReconcileAfter);
            });
            host.Clock.Advance(trial.ReconcileAfter!.Value.AddSeconds(-1) - host.Clock.Now);
            await host.InUnitAsync(async sp =>
            {
                await sp.GetRequiredService<STNG.EntityFrameworkCore.WalletStore>().ProvisionalAsync(child.Id,trial.Id,default);
                Assert.Null((await sp.GetRequiredService<IRepository<STNG.Wallet.UsagePermit,Guid>>().GetAsync(trial.Id)).ProvisionalAt);
            });
            host.Clock.Advance(TimeSpan.FromSeconds(1));
            using var deadline = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(45));
            while (true)
            {
                bool charged = false;
                await host.InUnitAsync(async sp =>
                {
                    var p = await sp.GetRequiredService<IRepository<STNG.Wallet.UsagePermit,Guid>>().GetAsync(trial.Id);
                    charged = p.ProvisionalAt.HasValue;
                    Assert.Null(p.SettledMinutes);
                });
                if (charged) break;
                await Task.Delay(250,deadline.Token);
            }
            await host.InUnitAsync(async sp =>
            {
                var store = sp.GetRequiredService<STNG.EntityFrameworkCore.WalletStore>();
                var report = Guid.NewGuid();
                var before = await store.BalanceAsync(family.Id,child.Id,default);
                Assert.True(await store.ReceiveAsync(family.Id,child.Id,trial.DeviceId,trial.Id,report,1,default));
                Assert.Equal(before,await store.BalanceAsync(family.Id,child.Id,default));
                Assert.True(await store.SettleVerifiedAsync(family.Id,child.Id,trial.DeviceId,trial.Id,report,1,default));
                Assert.True(await store.SettleVerifiedAsync(family.Id,child.Id,trial.DeviceId,trial.Id,report,1,default));
                Assert.Equal(before + (graceMinutes == 1 ? 0 : 1),await store.BalanceAsync(family.Id,child.Id,default));
                var ledger = await sp.GetRequiredService<IRepository<STNG.Wallet.WalletEntry,Guid>>()
                    .GetListAsync(e => e.UsagePermitId == trial.Id);
                Assert.Equal(-1,ledger.Sum(e => e.Minutes));
                var debits = ledger.Where(e => e.Reason == "Provisional usage").ToList();
                var corrections = ledger.Where(e => e.Reason == "Verified usage correction").ToList();
                Assert.Equal(-2, debits.Sum(e => e.Minutes));
                Assert.Equal(1, corrections.Sum(e => e.Minutes));
                Assert.All(corrections, credit =>
                {
                    var debit = Assert.Single(debits, entry => entry.LotId == credit.LotId);
                    Assert.Equal(debit.ExpiresAt, credit.ExpiresAt);
                    Assert.InRange(credit.Minutes, 1, -debit.Minutes);
                });
            });
        }
    }
    private async Task<HttpResponseMessage> FormAsync(string path, Dictionary<string, string> values, string? bearer = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(values) };
        if (bearer != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return await host.Client.SendAsync(request);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode) return;
        var info = response.Content.Headers.ContentType?.MediaType == "application/json"
            ? await response.Content.ReadFromJsonAsync<JsonElement>() : default;
        string? error = info.ValueKind == JsonValueKind.Object && info.TryGetProperty("error", out var field) &&
            field.ValueKind == JsonValueKind.String ? field.GetString() : null;
        Assert.Fail($"{response.RequestMessage?.RequestUri?.AbsolutePath} returned {(int)response.StatusCode} {error}");
    }

    private static async Task<JsonElement> SuccessAsync(HttpResponseMessage response)
    {
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
