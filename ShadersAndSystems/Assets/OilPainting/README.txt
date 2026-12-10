ÓLEO · ESTUDIO JUNTO AL MAR — Unity 6 / URP 17

Abrir Assets/Scenes/OilPainting.unity.
Escena independiente: terracota, girasoles, limones, lino y costa pintada.
Crear de nuevo: Tools > Oil Painting > Create dedicated scene.
El constructor pide guardar cambios pendientes antes de cambiar de escena.
Aplicar el nuevo acabado a los materiales existentes:
Tools > Oil Painting > Apply impasto pastel style (conserva la composición y la manta).
Capture current scene guarda una captura de la cámara actual sin reconstruir nada.

PLAY
Botón derecho: orbitar. Rueda: acercar. R: volver. F1: ocultar interfaz.
El panel permite variar tamaño de pincelada, relieve y comparar sin pintura.
En Play se usan copias de los materiales; la paleta guardada no se modifica.

SHADER: ShadersAndSystems/Oil Paint
Asignar a materiales opacos. No requiere Renderer Features.
El acabado impasto usa ImpastoPigment.png e ImpastoRelief.png, dos atlas lineales
de 1024 con mipmaps. Son trazos procedurales superpuestos, no una captura pegada.
Rebake impasto textures los regenera de manera determinista en el Editor.
Para materiales nuevos: asignar ambos atlas y activar Use layered brush textures.
Sin esa opción, conserva la alternativa procedural sin texturas auxiliares.
Admite albedo UV y colores de vértice, luz principal, sombras, luces adicionales,
niebla URP, instancing y Forward/Forward+/Deferred (pase UniversalForwardOnly).
Las pinceladas usan proyección triplanar en espacio del objeto: no nadan con la
cámara, ni necesitan UV para el pigmento o el relieve. La trama de lienzo usa UV.

CONTROLES DEL MATERIAL
Pigment color / Albedo: color base y textura opcional.
Pigment variation: mezcla pigmentos claros y oscuros entre trazos de pintura.
Warm and cool dabs: pigmento cálido y frío dentro del mismo color.
Pastel pigment mixing: mezcla de blanco y aporte lavanda en sombras.
Dry brush scumble: pigmento cremoso y seco en los surcos y bordes de la pincelada.
Brushwork density: aumentar = pinceladas menores. La escala del mesh influye;
en geometría con escala no uniforme conviene aplicar la escala antes de exportar.
Brush direction / Direction variation / Dab length: gesto y forma de la pincelada.
Paint relief / Bristle ridges: espesor aparente y surcos del pincel. El relieve
también se ilumina sobre los fondos Unlit para que cielo y nubes tengan empaste.
Canvas weave: trama fina, filtrada a distancia.
Shadow pigment / Light pigment: temperatura de sombras y luces.
Value groups / Value transition softness: agrupar valores de iluminación.
Paint gloss / Raised paint highlights: brillo de los bordes de pintura.

ALCANCE
Es una primera aproximación procedural al óleo, pensada para geometría 3D.
El relieve modifica las normales; no desplaza geometría ni cambia siluetas.
Las direcciones procedurales no siguen anatomía ni composición automáticamente.
Para un retrato como las referencias, se necesita además dirección artística en
el modelo, albedo y orientación de pinceladas por zona.
No incluye transparencia, lightmaps bakeados, motion vectors ni Meta pass.
Ruta con atlas: 12 lecturas de textura de pincel por fragmento, unos 10.7 MiB de
atlas con mipmaps sin compresión. Alternativa procedural: 27 evaluaciones de dab.
Validado con los tiers PC/Mobile en Metal; evaluar FPS y memoria en dispositivos.

VALIDAR
Tools > Oil Painting > Build scene and validate, o Validate and capture.
Comprueba compilación, render PC/Mobile, relieve, pigmento, tamaño de pincelada y
estabilidad entre cuadros inmóviles, mezcla pastel y alternativa sin atlas.
Comprueba también la importación lineal con mipmaps de las texturas.
Capturas e informe en Logs/OilPaintingValidation.
No altera los renderers, perfiles ni las otras escenas del proyecto.
