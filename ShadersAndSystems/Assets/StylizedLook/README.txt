STYLIZED LOOK — MOODS GLOBALES TOON (Unity 6 / URP 17)

QUE ES
Un perfil (StylizedLookProfile) define el "look" completo de una escena:
luz toon con rampa, sombras de color, luz ambiente de tres colores, rim,
brillo especular, niebla estilizada (distancia + altura), contornos, colores
del cielo toon, luces practicas (faroles/ventanas) y gradacion de color.
Todos los materiales con ShadersAndSystems/Stylized Lit leen esos valores
como globales: cambiar de perfil re-estiliza la escena sin tocar materiales.

PROBAR
Abrir Assets/Scenes/StylizedLook.unity (o Tools > Stylized Look > Create demo scene).
Play: teclas 1-4 cambian de mood con transicion; F1 oculta el panel.
WASD mover, Q/E bajar/subir, click derecho mirar, Shift rapido, R reiniciar.
Moods de ejemplo: Dia soleado, Hora dorada, Noche de luna, Bosque con niebla.

LOOK MANAGER (Tools > Stylized Look > Look Manager)
- Perfiles: aplicar, duplicar, agregar y ver la tira de color de cada mood
  (cielo | rampa sombra->luz | sol | sombra | rim | niebla).
- Comparar / mezclar: elige dos perfiles y arrastra el slider para ver la
  mezcla en la escena (en edicion), util para revisar transiciones.
- Vistas de revision: Iluminacion (albedo gris), Valores (escala de grises para
  revisar lectura y contraste), Rampa (donde caen las bandas), Albedo (paleta).
- Herramientas: bake de normales de contorno, conversion de materiales,
  seleccionar todos los objetos Stylized Lit.
- Abajo se edita el perfil activo; los cambios se ven en vivo y se guardan en el asset.

FLUJO PARA ARTISTAS
1. Agregar el controlador a cualquier escena (Look Manager > Agregar controlador).
2. Convertir materiales: seleccionar objetos o materiales > "Convertir materiales".
   Se conservan albedo, color y emision.
3. Contornos en meshes con aristas duras: seleccionar el objeto > "Bake normales de
   contorno". Guarda normales suavizadas en UV3 (copia del mesh si es un FBX)
   y activa "Normales del contorno: SmoothedUV3" en sus materiales.
4. Ajustar el mood en el perfil, no en los materiales. En el material solo se
   tocan excepciones: mover terminador, tinte de sombra (ej. piel mas calida),
   cantidad de rim/especular, grosor del contorno (0 = sin contorno), emision.
5. Ventanas y faroles: emision con "Sigue luces practicas" + las Light en la
   lista Practical Lights del controlador. El perfil decide si se encienden.

CLAVES DEL SOMBREADO
- La rampa (Gradient) va de lado oscuro (izq.) a iluminado (der.). Negro = color
  de sombra, blanco = luz del sol. Claves cercanas = bandas nitidas; claves
  separadas = transicion suave/pictorica. Colores intermedios tinen la banda
  del terminador (ej. naranja en la hora dorada).
- Color de sombra multiplica la luz del sol: sombras de color, nunca grises.
- Las sombras proyectadas caen dentro de la banda oscura de la misma rampa.
- Luces puntuales usan la misma rampa y una atenuacion en escalones.
- Niebla: color cercano -> lejano (por defecto el horizonte del cielo, para que
  el fondo se funda), curva y opacidad maxima; niebla baja por altura.
- Contorno: casco invertido, grosor constante en pixeles (relativo a 1080p),
  se afina con la distancia y toma color del objeto (outline usa albedo).

INTEGRACION
- Cielo: el perfil usa una copia en memoria de un material Toon Sky (SkyToons);
  el asset no se modifica y la escena se guarda con el material original.
- Agua y shaders no estilizados reciben ambiente trilight y niebla de Unity
  aproximados al perfil, para que queden dentro del mismo mood.
- Post: un Volume global oculto (no se guarda en la escena) aplica exposicion,
  contraste, saturacion, filtro de color, bloom y vineta del perfil.
- Para otros shaders: #include "Assets/StylizedLook/Shaders/StylizedLook.hlsl"
  y usar LookRamp, LookShadowColor, LookAmbient, LookApplyFog.

COSTO
Un pase forward + un pase de contorno por material; sin texturas extra salvo una
rampa global de 256x2. Sin keywords nuevas por perfil. Cambiar de perfil solo
actualiza globales (sin recompilar ni duplicar materiales).

VALIDACION
Tools > Stylized Look > Validate and capture (con la escena abierta): compila el
shader, renderiza los perfiles en PC y Mobile, verifica que sean distintos, que
las vistas de revision, los contornos y la mezcla funcionen. Capturas en
Logs/LookValidation.
