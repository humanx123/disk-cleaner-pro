# DiskCleanerPro - Windows Disk Cleaner

## Descripción
Aplicación de Windows (WPF/C#) para limpiar y optimizar espacio en discos duros. 
Funcionalidades incluyen:
- Escaneo de archivos temporales, cachés y residuos
- Detección de archivos grandes
- Búsqueda de archivos duplicados
- Eliminación de carpetas vacías
- Limpieza de cachés de navegadores
- Reportes detallados

## Estado Actual
**⚠️ PROYECTO EN DESARROLLO**

El proyecto está parcialmente desarrollado pero con problemas de compilación:

### Problemas Técnicos
1. **SDK .NET 10**: El proyecto fue creado para .NET 10.0 pero hay incompatibilidades con las dependencias NuGet
2. **Paquetes NuGet**: Algunos paquetes necesitan versiones específicas que no están disponibles
3. **Dependencias MahApps.Metro**: Referencias a temas y estilos que requieren instalación manual

### Alternativa Disponible
Para una solución funcional inmediata, usa el script PowerShell:
```powershell
.\LIBERAR_DISCO_SEGURO.ps1
```

Ubicado en: `C:\Users\fidel\Desktop\LIBERAR_DISCO_SEGURO.ps1`

## Requisitos para Compilar
- .NET 8.0 SDK (recomendado)
- Windows 10 o 11
- PowerShell 5.1+

## Estructura del Proyecto
```
DiskCleanerPro/
├── App.xaml              # Configuración de la aplicación
├── DiskCleanerPro.csproj # Archivo del proyecto
├── Assets/               # Recursos (iconos, imágenes)
├── Converters/           # Convertidores personalizados
├── Models/               # Modelos de datos
├── Services/             # Servicios de negocio
├── ViewModels/           # Lógica de vista
└── Views/                # Vistas XAML
```

## Uso
1. Ejecutar como administrador
2. Seleccionar unidad disco a escanear
3. Elegir categorías de archivos a limpiar
4. Confirmar y ejecutar limpieza

## Licencia
MIT

## Autor
DiskCleanerPro Team
