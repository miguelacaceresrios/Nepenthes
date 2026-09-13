using GymDrinks.Application.Common.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace GymDrinks.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected FileContentResult Download(GeneratedFile file) => File(file.Content, file.ContentType, file.FileName);
}
