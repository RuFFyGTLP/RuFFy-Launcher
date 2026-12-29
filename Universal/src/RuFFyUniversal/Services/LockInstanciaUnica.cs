using System.IO;
using System.Threading;

namespace RuFFyUniversal.Services;

/// <summary>
/// Lock de instancia única (Fase 2). Usa un Mutex con nombre global;
/// si otra instancia está abierta, se avisa y la app puede salir.
/// </summary>
public class LockInstanciaUnica : IDisposable
{
    private const string NombreMutex = "Local\\RuFFyUniversalLauncher";
    private Mutex? _mutex;

    /// <summary>
    /// Intenta tomar el lock. Devuelve true si esta instancia es la única;
    /// false si ya hay otra instancia abierta.
    /// </summary>
    public bool IntentarTomar()
    {
        _mutex = new Mutex(true, NombreMutex, out bool creadaNueva);
        if (!creadaNueva)
        {
            // Otra instancia tiene el mutex: intentarlo sin esperar
            try
            {
                return _mutex.WaitOne(TimeSpan.Zero);
            }
            catch (AbandonedMutexException)
            {
                // La instancia anterior murió sin liberar: la tomamos
                return true;
            }
        }
        return true;
    }

    public void Dispose()
    {
        if (_mutex is not null)
        {
            try
            {
                _mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // No éramos dueños: otra instancia ya lo liberó
            }
            _mutex.Dispose();
            _mutex = null;
        }
    }
}