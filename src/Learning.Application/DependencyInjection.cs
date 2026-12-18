using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Learning.Application.Interfaces;
using Learning.Application.Services;

namespace Learning.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ICourseService, CourseService>();
        services.AddScoped<ICurriculumService, CurriculumService>();
        services.AddScoped<IEnrollmentService, EnrollmentService>();

        return services;
    }
}
