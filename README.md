# DiskCleanerPro

Limpiador de disco para Windows 10 y 11 (WPF, .NET 10).

**Descarga:** `DiskCleanerPro.exe` en [Releases](https://github.com/humanx123/disk-cleaner-pro/releases). No necesita instalación ni .NET.

## Qué hace
- **Limpieza:** temporales, caché de navegadores, descargas de Windows Update, registros, informes de errores, miniaturas y Papelera. Es un borrado permanente y pide confirmación.
- **Archivos grandes, duplicados y carpetas vacías:** busca en la carpeta que elijas. Los archivos van a la Papelera y de cada duplicado siempre queda una copia.

## Seguridad
- Solo borra los archivos que mostró el análisis; los que están en uso se omiten.
- No sigue enlaces a otras carpetas ni busca en Windows, Archivos de programa o AppData.
- No toca controladores, cuarentena de Defender ni `Windows.old`.
- Para limpiar carpetas de Windows, usa **Reiniciar como administrador**.

## Compilar
```
dotnet run --project Tests
dotnet publish DiskCleanerPro -c Release -o publicar
```

Licencia MIT
