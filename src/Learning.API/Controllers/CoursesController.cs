using Learning.API.Security;
using Learning.Application.DTOs;
using Learning.Application.Interfaces;
using Learning.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Learning.API.Controllers;

[ApiController]
[Route("api/courses")]
public sealed class CoursesController : ControllerBase
{
    private readonly ICourseService _courseService;
    private readonly ICurriculumService _curriculumService;
    private readonly IEnrollmentService _enrollmentService;

    public CoursesController(
        ICourseService courseService,
        ICurriculumService curriculumService,
        IEnrollmentService enrollmentService)
    {
        _courseService = courseService;
        _curriculumService = curriculumService;
        _enrollmentService = enrollmentService;
    }

    /// <summary>02. Course catalog with search, category, level, and Gratis/Premium filters (published only by default; includeDrafts=true requires Teacher/Admin).</summary>
    [HttpGet(Name = "02_GetCourses")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResultDto<CourseSummaryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResultDto<CourseSummaryDto>>> GetCourses(
        [FromQuery] string? search,
        [FromQuery] Guid? categoryId,
        [FromQuery] string? categorySlug,
        [FromQuery] string? accessTier,
        [FromQuery] string? level,
        [FromQuery] bool includeDrafts = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        CancellationToken cancellationToken = default)
    {
        var actor = HttpContext.GetOptionalActor();
        var filter = new CourseCatalogFilterDto(search, categoryId, categorySlug, accessTier, level, includeDrafts, page, pageSize);
        var catalog = await _courseService.GetCatalogAsync(filter, actor, cancellationToken);
        return Ok(catalog);
    }

    /// <summary>03. Retrieves course details (title, description, level, requirements, modules) according to caller permissions.</summary>
    [HttpGet("{id:guid}", Name = "03_GetCourseById")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(CourseDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CourseDetailDto>> GetCourseById(Guid id, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetOptionalActor();
        var detail = await _courseService.GetCourseDetailAsync(id, actor, cancellationToken);
        return Ok(detail);
    }

    /// <summary>04. Creates a new course in Draft status (Teacher or Administrator).</summary>
    [HttpPost(Name = "04_CreateCourse")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(CourseDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseDetailDto>> CreateCourse(
        [FromBody] CreateCourseRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var created = await _courseService.CreateCourseAsync(request, actor, cancellationToken);
        return CreatedAtRoute("03_GetCourseById", new { id = created.Id }, created);
    }

    /// <summary>05. Updates an existing course (owning Teacher or Administrator — RB-02).</summary>
    [HttpPut("{id:guid}", Name = "05_UpdateCourse")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(CourseDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseDetailDto>> UpdateCourse(
        Guid id,
        [FromBody] UpdateCourseRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var updated = await _courseService.UpdateCourseAsync(id, request, actor, cancellationToken);
        return Ok(updated);
    }

    /// <summary>06. Approves and publishes a draft course into the public catalog (Administrator only — RB-03 &amp; RB-12).</summary>
    [HttpPost("{id:guid}/publish", Name = "06_PublishCourse")]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType(typeof(CourseDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CourseDetailDto>> PublishCourse(Guid id, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var published = await _courseService.PublishCourseAsync(id, actor, cancellationToken);
        return Ok(published);
    }

    /// <summary>07. Adds an ordered module with pedagogical methodology template to a course.</summary>
    [HttpPost("{id:guid}/modules", Name = "07_AddModule")]
    [Authorize(Roles = RoleNames.TeacherOrAdmin)]
    [ProducesResponseType(typeof(ModuleDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ModuleDetailDto>> AddModule(
        Guid id,
        [FromBody] CreateModuleRequestDto request,
        CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var created = await _curriculumService.AddModuleAsync(id, request, actor, cancellationToken);
        return Created($"/api/modules/{created.Id}", created);
    }

    /// <summary>08. Enrolls the authenticated student in a published course (validates Premium via Billing and prevents duplicates).</summary>
    [HttpPost("{id:guid}/enroll", Name = "08_EnrollInCourse")]
    [Authorize(Roles = RoleNames.Student)]
    [ProducesResponseType(typeof(EnrollmentResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<EnrollmentResponseDto>> EnrollInCourse(Guid id, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var enrollment = await _enrollmentService.EnrollAsync(id, actor, cancellationToken);
        return Created("/api/enrollments/me", enrollment);
    }

    /// <summary>09. Inter-service access contract consumed by Assessment (Sebastian) and Tutors (Leonela): returns { courseId, enrolled, allowed }.</summary>
    [HttpGet("{id:guid}/access", Name = "09_CheckCourseAccess")]
    [Authorize(Roles = RoleNames.AnyAuthenticated)]
    [ProducesResponseType(typeof(CourseAccessResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CourseAccessResponseDto>> CheckCourseAccess(Guid id, CancellationToken cancellationToken)
    {
        var actor = HttpContext.GetRequiredActor();
        var access = await _enrollmentService.CheckCourseAccessAsync(id, actor, cancellationToken);
        return Ok(access);
    }

    /// <summary>10. Documented published course content contract for Tutors.API (Leonela): exposes methodology, lessons, and resources of published courses.</summary>
    [HttpGet("{id:guid}/tutor-context", Name = "10_GetTutorCourseContext")]
    [AllowAnonymous]
    [TutorsContractAuthorize]
    [ProducesResponseType(typeof(TutorCourseContextDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<TutorCourseContextDto>> GetTutorCourseContext(Guid id, CancellationToken cancellationToken)
    {
        var isInternalTutors = HttpContext.Items.TryGetValue(TutorsContractAuthorizeAttribute.InternalTutorsItemKey, out var flag)
            && flag is true;
        var actor = isInternalTutors ? null : HttpContext.GetRequiredActor();

        var context = await _courseService.GetTutorCourseContextAsync(id, actor, isInternalTutors, cancellationToken);
        return Ok(context);
    }
}
