using Nepenthes.Application.Common.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Nepenthes.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected FileContentResult Download(GeneratedFile file) => File(file.Content, file.ContentType, file.FileName);
}
