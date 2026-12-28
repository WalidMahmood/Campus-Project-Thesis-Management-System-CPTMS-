namespace CPTMS.Services
{
    // Runs form posts one after another. When a user double-clicks a button, the second
    // request waits, then sees what the first one saved, so nothing is created twice.
    public class OneSaveAtATimeMiddleware
    {
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private readonly RequestDelegate _next;

        public OneSaveAtATimeMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Reading pages never waits. Login changes no project data and is slow, so it does not wait either.
            if (!HttpMethods.IsPost(context.Request.Method) || context.Request.Path.StartsWithSegments("/Account/Login"))
            {
                await _next(context);
                return;
            }

            await Gate.WaitAsync(context.RequestAborted);
            try
            {
                await _next(context);
            }
            finally
            {
                Gate.Release();
            }
        }
    }
}
