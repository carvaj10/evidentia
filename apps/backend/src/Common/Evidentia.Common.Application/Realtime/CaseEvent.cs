namespace Evidentia.Common.Application.Realtime;

// Real-time message pushed to the frontend - the shape of packages/contracts/event.schema.json
// (serialized in snake_case: type, case_id, timestamp, payload).
public sealed record CaseEvent(string Type, Guid CaseId, DateTime Timestamp, object? Payload);
