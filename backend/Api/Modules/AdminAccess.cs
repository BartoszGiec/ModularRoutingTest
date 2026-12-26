namespace Api.Modules;

/// <summary>Gate for admin-panel mutations (spec decision 45, task 08): PATCH
/// /api/modules/{id} answers only when the host runs in the Development environment AND
/// the Modules:AdminPanelEnabled flag is set. The gate covers the API, not just the UI —
/// a production host refuses every mutation even if someone rebuilds the frontend. Pure
/// function so unit tests cover every combination without hosting a web server. Reads stay
/// public: the frontend core depends on GET /api/modules for route and menu filtering, and
/// blocking it would take the dashboard down with the panel.</summary>
public static class AdminAccess
{
    public static bool IsAllowed(bool isDevelopment, bool adminPanelEnabled) =>
        isDevelopment && adminPanelEnabled;
}