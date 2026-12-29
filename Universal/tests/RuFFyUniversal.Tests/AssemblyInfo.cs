using Xunit;

// Localizador es un servicio estático con estado global (idioma activo).
// Los tests que cambian el idioma no pueden correr en paralelo con los
// que asumen el idioma por defecto ("es"): se deshabilita el paralelismo.
[assembly: CollectionBehavior(DisableTestParallelization = true)]
