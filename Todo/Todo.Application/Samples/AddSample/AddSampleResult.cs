using Core.Auditing;

namespace Todo.Application.Samples.AddSample;

public sealed record AddSampleResult(Guid SampleId) : IAuditableResult
{
    Guid? IAuditableResult.AuditResourceId => SampleId;
}
