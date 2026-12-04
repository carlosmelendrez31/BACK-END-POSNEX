namespace Posnex.BLL.Common;

/// <summary>El usuario no es miembro activo del negocio.</summary>
public sealed class BusinessAccessDeniedException() : Exception("No tienes acceso a este negocio.");
