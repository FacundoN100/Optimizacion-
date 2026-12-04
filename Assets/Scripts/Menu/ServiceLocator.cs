using System;
using System.Collections.Generic;

public static class ServiceLocator
{
    // Bootstrap registra el audio y el contador de FPS por la interfaz que usa el menú.
    private static readonly Dictionary<Type, object> _services = new();

    public static void Register<T>(T service) => _services[typeof(T)] = service;

    public static T Get<T>() => (T)_services[typeof(T)];

    public static bool TryGet<T>(out T service)
    {
        if (_services.TryGetValue(typeof(T), out object value) && value is T found)
        {
            service = found;
            return true;
        }
        service = default;
        return false;
    }

    public static void Unregister<T>(T service)
    {
        // Al cambiar de escena, una instancia anterior puede tener un reemplazo registrado.
        if (_services.TryGetValue(typeof(T), out object registered) && ReferenceEquals(registered, service))
        {
            _services.Remove(typeof(T));
        }
    }
}