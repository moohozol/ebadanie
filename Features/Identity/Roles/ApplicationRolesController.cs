using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using FluentValidation;
using RadzenBlazorTemplate.Models;

namespace RadzenBlazorTemplate.Features.Identity.Roles
{
    [Authorize]
    [Route("odata/Identity/ApplicationRoles")]
    public partial class ApplicationRolesController : ODataController
    {
       private readonly RoleManager<ApplicationRole> roleManager;
       private readonly IValidator<ApplicationRole> roleValidator;

       public ApplicationRolesController(RoleManager<ApplicationRole> roleManager, IValidator<ApplicationRole> roleValidator)
       {
           this.roleManager = roleManager;
           this.roleValidator = roleValidator;
       }

       partial void OnRolesRead(ref IQueryable<ApplicationRole> roles);

       [EnableQuery]
       [HttpGet]
       public IEnumerable<ApplicationRole> Get()
       {
           var roles = roleManager.Roles;
           OnRolesRead(ref roles);

           return roles;
       }

       partial void OnRoleCreated(ApplicationRole role);

       [HttpPost]
       public async Task<IActionResult> Post([FromBody] ApplicationRole role)
       {
           if (role == null)
           {
               return BadRequest(Result<object>.Failure("Role data is required."));
           }

           var validationResult = await roleValidator.ValidateAsync(role, HttpContext.RequestAborted);
           if (!validationResult.IsValid)
           {
               var message = string.Join(", ", validationResult.Errors.Select(error => error.ErrorMessage));
               return BadRequest(Result<object>.Failure(message));
           }

           OnRoleCreated(role);

           var result = await roleManager.CreateAsync(role);

           if (!result.Succeeded)
           {
               var message = string.Join(", ", result.Errors.Select(error => error.Description));

               return BadRequest(Result<object>.Failure(message));
           }

           return Created($"odata/Identity/Roles('{role.Id}')", role);
       }

       partial void OnRoleDeleted(ApplicationRole role);

       [HttpDelete("{Id}")]
       public async Task<IActionResult> Delete(string key)
       {
           var role = await roleManager.FindByIdAsync(key);

           if (role == null)
           {
               return NotFound();
           }

           OnRoleDeleted(role);

           var result = await roleManager.DeleteAsync(role);

           if (!result.Succeeded)
           {
               var message = string.Join(", ", result.Errors.Select(error => error.Description));

               return BadRequest(Result<object>.Failure(message));
           }

           return new NoContentResult();
       }
    }
}