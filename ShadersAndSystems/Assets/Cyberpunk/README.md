# AFTER HOURS — Cyberpunk

Abrir `Assets/Scenes/Cyberpunk.unity` y presionar **Play**. Es una escena independiente; no necesita las otras demos y no cambia su iluminación ni los assets del render pipeline.

Un callejón nocturno con tienda de ramen, carteles de neón, edificios modulares, ventanas, cables, cañerías, aire acondicionado, máquina de bebidas y ciudad distante. El cielo procedural combina gradiente nocturno, resplandor urbano, nubes lentas y luna creciente. La calle tiene humedad irregular, reflejo planar de la escena y una distorsión suave animada. Lluvia fina, dos salidas de vapor, bruma baja y pequeñas fluctuaciones de luz completan la atmósfera.

## Explorar

- Mantener botón derecho del mouse para mirar y moverse.
- **WASD**: desplazamiento; **Q/E**: bajar/subir; **Shift**: acelerar.
- **R**: volver al encuadre inicial.

## Editar

- `03 / Neon and signage`: carteles y letras, con meshes y atlas persistentes.
- `05 / Atmosphere`: luces locales y sistemas de partículas.
- `Night grade / bloom and tonemapping`: perfil Volume con bloom, ACES y color.
- `Wet street / planar reflection`: resolución e intervalo de actualización del reflejo.
- Materiales y meshes guardados en `Assets/Cyberpunk/Demo`.

Los cuatro shaders propios están en `Shaders`: **Night Sky**, **Neon**, **Wet Road** y **Atmosphere**. Las fachadas usan URP/Lit con texturas de concreto y persianas generadas localmente. La geometría decorativa se combina por grupo/material para reducir draw calls; los carteles y las luces siguen separados.

El reflejo se renderiza a 1024 píxeles de ancho cada dos frames; omite sombras, postprocesado, suelo y partículas. Es una aproximación planar para una calle horizontal, no un sistema general de reflejos para todas las superficies. Vapor y bruma usan partículas transparentes con intersección suave, no volumetría física.

## Herramientas

- **Tools > Cyberpunk > Create or rebuild demo scene**: reconstruye esta demo y sus assets generados. Guardar antes la escena abierta. Los cambios manuales dentro de la demo generada se reemplazan al reconstruirla.
- **Validate and capture**: comprueba shaders, materiales, reflejos y partículas; captura vista principal, detalle y skyline en `Logs/CyberpunkValidation`.
- **Validate animation in Play**: comprueba el reflejo y los emisores durante Play, captura y vuelve al modo de edición.

Para automatización local con Unity ya abierto, `Temp/Cyberpunk.request` acepta exactamente `build`, `capture` o `play`. El pedido se consume una vez; crear el archivo después de que Unity haya terminado de compilar los scripts.
