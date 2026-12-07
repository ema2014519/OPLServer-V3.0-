# OPL-Server — PS2 Slim Edition v2.1 (.NET 8)

Fork / edición mejorada de **OPL-Server**, un servidor SAMBA (SMBv1) dedicado y ligero para **Open PS2 Loader (OPL)**.

## Autor de esta edición (Fork)
- **Firewar** — `firewar7049@gmail.com`

## Mejoras de esta edición
- **Migración a .NET 8**: Proyectos actualizados a SDK-style (`net8.0` / `net8.0-windows`) con publicación en un único ejecutable autocontenido (`PublishSingleFile`).
- **Diseño moderno PS2 Slim**: Ventana sin bordes inspirada en PlayStation 2 Slim, navegación por pestañas (`Consola & Registros`, `Red & Servidor`, `Juegos (PS2)`, `Acerca de`), botones redondeados, icono minimalista y visor de logs con badges de severidad.
- **Red y configuración**: Soporte para enlazar a una IP específica (`ServerIP` / `/IP=...`) y nombre de recurso compartido configurable (`ShareName`).
- **Corrección de bugs**: Fix de `/NOLOG`, propagación de errores al iniciar el servidor, `BeginInvoke` + límite de historial en logs, cierre seguro de `LogWriter` y compatibilidad de `SMBServer.Stop()` en .NET 8.

## Créditos originales
- **OPL-Server**: Proyecto original por **MaRioLo** ([elmariolo/OPL-Server](https://github.com/elmariolo/OPL-Server))
- **SMBLibrary**: Librería SMB por **Tal Aloni**
