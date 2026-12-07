STYLIZED VFX — PARTICULAS TOON Y ATMOSFERA (Unity 6 / URP 17)

PROBAR
Abrir Assets/Scenes/StylizedVFX.unity (o Tools > Stylized VFX > Create demo scene).
Es la isla de StylizedLook con efectos; la escena StylizedLook original no cambia.
Play: 1-4 cambian el mood y los efectos reaccionan (luciernagas de noche,
polvo con sol, niebla y rayos con bruma). WASD/Q/E/click derecho: camara.

VFX LIBRARY (Tools > Stylized VFX > VFX Library)
- Presets: Crear (en el pivote de la Scene view), Asignar a la seleccion,
  Editar (preset + material en la misma ventana, en vivo), Duplicar.
- Atmosfera: crear rayos de luz, crear volumen de niebla, alinear rayos al sol.
- Escena: reiniciar particulas (simula 2 s para revisar), seleccionar efectos.

PARTICULAS (ShadersAndSystems/Stylized Particle + StylizedParticlePreset)
- Cada textura es un "campo de forma" (R). El alfa de la particula ERODE la forma:
  en vez de desvanecerse, la bocanada se achica desde el borde con corte limpio.
  Material en "Fade" para motas/luciernagas que si se desvanecen.
- Color de nucleo (fuego), color de borde (humo con contorno, llamas rojas),
  ruido animado por particula, luz toon con la rampa y sombra del Look.
- Blend Alpha (humo, hojas) o Additive (chispas, polvo, luciernagas).
- Soft particles y desvanecido cerca de la camara.
- El preset arma todos los modulos: emision, forma del emisor, velocidad,
  gravedad, viento, arrastre, turbulencia, tamano/giro/color en el tiempo,
  estirado por velocidad. Un cambio en el preset actualiza todas sus instancias.
- Integracion con el Look: "Luces practicas" (aparecen de noche) y "Luz del sol"
  (solo con sol fuerte) escalan la emision automaticamente.
Libreria: humo de chimenea, fuego, chispas, humo de fogata, hojas, polvo, luciernagas.
Texturas procedurales: Tools > Stylized VFX > Rebake shape textures.

RAYOS DE LUZ (LightShaftGroup + Stylized Light Shaft)
Rayos en planos cruzados, un solo mesh. Llegan desde el sol y terminan en el
objeto; siguen la rotacion del sol del Look. Color = luz principal. Bandas toon,
franjas que derivan, pulso lento, fundido con la geometria, la camara y la niebla.
Fuerza completa con bruma (niebla baja del perfil), sutiles en dias despejados.

NIEBLA FALSA (FogCardVolume + Stylized Fog Card)
Cartas verticales orientadas a la camara repartidas en una caja (un mesh).
Borde de nube recortado, dos tonos, interseccion suave, se apagan al acercarse.
Toman el color de la niebla baja del perfil y su opacidad sube con ella:
bancos espesos en "Bosque con niebla", casi nada en "Dia soleado".
"Hollow center" deja libre el centro (niebla de costa alrededor de una isla).

FUEGO
ToonFlickerLight: parpadeo en escalones (no una onda suave) para la luz del fuego.

COSTO
Un pase por material, sin texturas de pantalla extra salvo la profundidad de URP.
Rayos y niebla: un draw call por grupo. Sin keywords nuevas.

VALIDACION
Tools > Stylized VFX > Validate and capture (escena StylizedVFX abierta): compila
los shaders y, en PC y Mobile, verifica efectos visibles en los 4 moods, rayos
alineados al sol, luciernagas solo de noche, polvo solo con sol y niebla que se
espesa con el perfil. Capturas generales y de cerca en Logs/VFXValidation.
