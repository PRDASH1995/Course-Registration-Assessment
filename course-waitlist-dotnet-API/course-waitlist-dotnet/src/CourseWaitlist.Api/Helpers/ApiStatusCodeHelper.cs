using CourseWaitlist;
using Microsoft.AspNetCore.Http;

namespace CourseWaitlist.Api.Helpers;

public static class ApiStatusCodeHelper
{
    public static int FromCandidateAction(CandidateActionStatus status) => status switch
    {
        CandidateActionStatus.Registered => StatusCodes.Status201Created,
        CandidateActionStatus.Waitlisted => StatusCodes.Status202Accepted,
        CandidateActionStatus.AlreadyRegisteredForCourse or CandidateActionStatus.CandidateAlreadyExists
            => StatusCodes.Status409Conflict,
        CandidateActionStatus.NotEligible => StatusCodes.Status422UnprocessableEntity,
        CandidateActionStatus.InvalidRequest or CandidateActionStatus.CourseNotOffered
            => StatusCodes.Status400BadRequest,
        CandidateActionStatus.Dropped or CandidateActionStatus.WithdrawnFromWaitlist
            or CandidateActionStatus.StatusUpdated => StatusCodes.Status200OK,
        CandidateActionStatus.NotRegistered => StatusCodes.Status404NotFound,
        _ => StatusCodes.Status500InternalServerError
    };
}
