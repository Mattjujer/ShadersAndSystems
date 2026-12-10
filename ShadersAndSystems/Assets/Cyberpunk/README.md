# AFTER HOURS — Cyberpunk

Abrir `Assets/Scenes/Cyberpunk.unity` y presionar **Play**. Es una escena independiente; no necesita las otras demos y no cambia su iluminación ni los assets del render pipeline.

Un callejón nocturno con tienda de ramen, carteles de neón, edificios modulares, ventanas, cables, cañerías, aire acondicionado, máquina de bebidas y ciudad distante. El cielo procedural combina gradiente nocturno, resplandor urbano, nubes lentas y luna creciente. La calle tiene humedad irregular, reflejo planar de la escena y una distorsión suave animada. Lluvia fina, dos salidas de vapor, bruma baja y pequeñas fluctuaciones de luz completan la atmósfera.

## Explorar

- Mantener botón derecho del mouse para mirar y moverse.
- **WASD**: desplazamiento; **Q/E**: bajar/subir; **Shift**: acelerar.
- **R**: volver al encuadre inicial.

## Editar

- `03 / Neon and signage`: ocho carteles editables con el componente **Neon Sign**. Seleccionar un objeto `Sign / ...` y cambiar sus controles en el Inspector.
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

## Neones y carteles editables

Cada `Neon Sign` permite editar texto (multilínea, minúsculas y acentos), color, intensidad, área máxima de texto, espaciado y marco. Las letras conservan sus proporciones y se ajustan al área disponible. La fuente debe contener los caracteres solicitados; los que no estén disponibles se reemplazan por `?`.

| Modo | Comportamiento |
| --- | --- |
| Constant | Encendido fijo. |
| Pulse | Respiración suave entre brillo mínimo y máximo. |
| Blink | Encendido/apagado periódico; `Tiempo encendido` ajusta la proporción. |
| Flicker | Variaciones rápidas e irregulares con caídas breves. |
| Broken | Largos períodos atenuados y ráfagas de encendido defectuoso. |
| Off | Emisión y luces vinculadas apagadas. |

`Velocidad`, `Brillo mínimo` y `Variación / semilla` permiten diferenciar los carteles. `Animar en el editor` activa la vista previa; sin ella se ven encendidos para facilitar la edición (excepto Off). En Play se animan automáticamente.

Las **luces vinculadas** reciben el mismo color y factor de parpadeo que las letras y el marco. `Gain` es la intensidad de cada luz por unidad de emisión: con intensidad 5 y gain 10, la luz produce 50 al máximo y 0 al apagar el cartel. Estas luces se excluyen de la animación antigua de `CyberpunkAmbience`.

Los carteles usan bloques de propiedades por renderer: cambiar uno no modifica los materiales compartidos ni otros carteles. Las letras se generan con la fuente dinámica y se reconstruyen al cargar la escena o al cambiar el texto. No es necesario regenerar la demo ni editar un atlas a mano. Mantener el componente activo para que genere y controle el cartel.

- Crear otro: **GameObject > Effects > Neon Sign**. Incluye una luz de derrame vinculada.
- Integrar una copia antigua de la escena: **Tools > Cyberpunk > Install editable neon signs**. Conserva los ajustes de carteles ya instalados.
- Comprobar edición y modos: **Tools > Cyberpunk > Validate editable neon signs**. Captura la escena original y un ejemplo temporal con texto/color diferentes; restaura los valores al terminar.

Desde scripts: `SetText(string)`, `SetColor(Color)`, `SetIntensity(float)` y `SetMode(NeonMode)`. `Refresh()` aplica cambios de configuración inmediatamente. No se generan materiales por cartel cuando se asigna el material Neon incluido.

Para automatización local con Unity ya abierto, `Temp/Cyberpunk.request` acepta `build`, `capture`, `play`, `neon` (instalar y validar) o `validate-neon` o `reload-neon` (recargar la escena guardada y verificar persistencia; requiere que no haya cambios sin guardar). El pedido se consume una vez; crear el archivo después de que Unity haya terminado de compilar los scripts.
