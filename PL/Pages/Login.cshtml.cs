using BLL.Models.Requests;
using BLL.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PL.Models.DTOs;

namespace PL.Pages
{
    public class LoginModel : PageModel
    {
        private readonly IAuthenticationService _authService;
        public LoginModel(IAuthenticationService authenticationService)
        {
            _authService = authenticationService;
        }

        [BindProperty]
        public LoginInputDTO Input { get; set; } = new();

        public string? ReturnUrl { get; set; }

        public void OnGet(string? returnUrl = null)
        {
            ReturnUrl = returnUrl;
        }

        public async Task<IActionResult> OnPostAsync(
            string? returnUrl = null)
        {
            ReturnUrl = returnUrl;

            if (!ModelState.IsValid)
            {
                return Page();
            }

            try
            {
                await _authService.LoginAsync(new AuthenticateUserRequest(
                    Input.UserName,
                    Input.Password));

                return LocalRedirect(
                    returnUrl ?? Url.Content("~/")!);
            }
            catch (UnauthorizedAccessException)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                return Page();
            }
            catch (InvalidOperationException)
            {
                ModelState.AddModelError(string.Empty, "Unable to sign in right now. Please try again.");
                return Page();
            }

        }
    }
}
