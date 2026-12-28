# Captura HDR

Capturas de pantalla que se ven bien con el HDR de Windows activado.

Con HDR, muchas herramientas de captura guardan los juegos y vídeos quemados y descoloridos. Captura HDR lee la pantalla en su rango completo y la convierte a un PNG normal, listo para pegar en WhatsApp, Discord o donde quieras.

## Uso

Abre `CapturaHDR.exe`. Se queda en la bandeja, junto al reloj.

| Tecla | Qué captura |
|---|---|
| **Ctrl + Impr Pant** | La zona que elijas arrastrando |
| **Mayús + Impr Pant** | La pantalla entera |
| **Ctrl + Mayús + Impr Pant** | La ventana activa |

- La captura se copia al portapapeles y se guarda en `Imágenes\Capturas HDR`.
- Con clic derecho en el icono puedes cambiar la carpeta, quitar el sonido o iniciarlo con Windows.
- Las teclas se cambian en `CapturaHDR.ini`, que se crea junto al programa.
- También funciona desde la consola: `CapturaHDR.exe --pantalla salida.png` o `--ventana salida.png`.

Eligiendo una zona se le quita el foco al juego un momento. Mientras juegas es mejor la pantalla entera.

## Cómo funciona

1. Captura con *Desktop Duplication* en coma flotante (scRGB), sin perder los brillos altos.
2. Lee el brillo del blanco de Windows en esa pantalla, para que el escritorio salga con sus colores normales.
3. Si hay contenido más brillante, comprime solo la parte alta y conserva el tono.

Sin HDR hace una captura normal. No instala nada ni se conecta a internet.

## Requisitos

Windows 10 (1809 o posterior) u 11 de 64 bits. Solo se ha probado en Windows 11, con una pantalla y una gráfica NVIDIA.

El ejecutable no está firmado, así que Windows puede avisar al abrirlo por primera vez.

## Compilar

Ejecuta `codigo\compilar.bat`. Usa el compilador de C# que ya trae Windows, sin instalar nada. Cierra antes el programa si está abierto.

## Licencia

[MIT](LICENSE) © 2026 Jx
