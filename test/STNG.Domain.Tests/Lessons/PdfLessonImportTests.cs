using System;
using System.Linq;
using STNG.FileManagement;
using Volo.Abp;
using Xunit;

namespace STNG.Lessons.Tests;

public class PdfLessonImportTests
{
    [Fact]
    public void Pinned_source_and_review_versions_preserve_history()
    {
        var parent = Guid.NewGuid();
        var family = Guid.NewGuid();
        var file = new FileAsset(Guid.NewGuid(),null,"test.pdf","pinned","files","application/pdf",".pdf",10,parent,parent);
        file.BeginValidation();
        file.BeginProcessing("test.pdf","application/pdf",".pdf",10);
        file.MarkReady(new string('a',64));
        file.PinPdfSource(family);
        Assert.Throws<BusinessException>(() => file.PinPdfSource(Guid.NewGuid()));
        Assert.Throws<BusinessException>(() => file.MarkDeleted());
        Assert.Throws<BusinessException>(() => file.ReplaceReadyContent("new.pdf","new","application/pdf",".pdf",12,new string('b',64),parent));
        var import = new PdfLessonImport(Guid.NewGuid(),family,file,parent,Guid.NewGuid(),2);
        import.Receive([new("A","First",1,2), new("B","Second",3,4)]);
        var version = import.Version;
        import.Adjust(version,[new("Combined","Reviewed content",1,4)]);
        Assert.Throws<BusinessException>(() => import.Accept(version,[0],parent,Guid.NewGuid));
        var draft = import.Accept(import.Version,[0],parent,Guid.NewGuid).Single();
        Assert.Equal("Reviewed content",draft.Draft.Content);
        Assert.Null(draft.CurrentRevisionId);
        Assert.Equal(parent,import.ReviewedByParentId);
        Assert.Throws<BusinessException>(() => import.Accept(import.Version,[0],parent,Guid.NewGuid));
    }
}
