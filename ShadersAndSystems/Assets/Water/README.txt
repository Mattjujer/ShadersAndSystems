AGUA TOON — FLOTACION E INTERACCIONES (Unity 6 / URP 17)

PROBAR
Abrir Assets/Scenes/WaterToon.unity y pulsar Play.
La balsa se mueve sola y deja ondas/espuma; la caja y la boya flotan.
La estela de movimiento tiene dos brazos en V que se abren y se fragmentan;
queda anclada al recorrido y se disuelve aun cuando la balsa se detiene/gira.
WASD: camara. Click derecho: mirar. Q/E: bajar/subir. Shift: acelerar.
Tab: sumergirse. R: reiniciar camara.
Flechas: conducir la balsa (desactiva el piloto). P: alternar piloto.
Espacio: dar un impulso a la balsa y provocar una nueva interaccion al caer.
Al entrar al agua aparece un estallido de gotas toon. A velocidad alta la
balsa lanza spray por ambos lados de la proa; el balanceo leve no lo activa.

ESTETICA
Water.mat usa ShadersAndSystems/Water Toon con la paleta azul/turquesa original.
La superficie toma una lectura mas ilustrada: uniones suaves entre zonas de
profundidad, destellos blancos aislados y bordes de espuma mas graficos.
Los acentos son pequenos ovalos alargados, con posicion, tamano y ciclo de
vida propios en espacio de mundo, sin una textura de reflejos repetida.
El detalle subpixel pierde intensidad al alejarse para evitar parpadeo.
La espuma combina un borde blanco irregular y una base sutil derivada de
los mismos colores del agua; conserva fragmentos sueltos fuera del borde.
Illustrated surface glints ajusta los acentos; Graphic contact rim controla
la linea blanca; Soft depth transitions suaviza el paso entre profundidades.
Crest strength, shallow transparency y soft environment reflection ajustan
la lectura del agua. Moving object foam controla la espuma de las estelas.
Shore wash reach/coverage controlan la espuma de la orilla. La profundidad
y la pendiente del receptor delimitan una franja que avanza con la crecida,
retrocede y pierde cobertura al caer la ola, dejando fragmentos dispersos.
El contacto de primitivas usa su forma local y la transformacion completa:
rocas elipsoidales, cajas, cilindros y capsulas, incluso girados o con escala
no uniforme y padres transformados. El contorno se evalua a la altura real
de la superficie desplazada. Las rocas no reciben tambien lavado de orilla;
se evita el segundo reborde alejado. El suavizado del borde esta acotado.
Las mallas no reconocidas usan la profundidad visible, sin anillos inventados.
Se conservan las causticas, la densidad submarina y el cielo difuso al mirar
hacia arriba. El material anterior queda en Water_Realistic.mat.
Las causticas son la luz concentrada por las olas sobre el fondo: focos
pequenos con halos difusos y bordes suaves. Sus centros producen destellos
breves que aparecen y se desvanecen con la fase local de la ola. La posicion,
forma e intensidad varian por foco, con poca cobertura y sin trazar contornos.

FLOTACION EN OTROS OBJETOS
Usar un Rigidbody dinamico y un Collider con escala del objeto raiz igual a 1.
Agregar WaterBuoyantBody. Footprint define los cuatro puntos de apoyo y el
quinto esta en el centro. Support height y Draft determinan cuanto se sumerge.
Vertical damping y Upright stability evitan rebotes/vuelcos excesivos.
Water drag y Angular drag controlan el movimiento dentro del agua.
Wave alignment alinea el objeto con la inclinacion de las olas y Flow
influence transmite el movimiento orbital suave del agua. La amortiguacion
se calcula respecto a la velocidad del agua, conservando el balanceo.
Oleaje leve de la demo: altura 0.16, longitud 10, velocidad 0.65.
Water se detecta por posicion si no se asigna una superficie explicitamente.
Agregar WaterRippleEmitter para ondas y estela al moverse/entrar al agua.
El emisor limita eventos por distancia, velocidad e intervalo; el balanceo
vertical de un objeto quieto no genera ondas continuamente.
Impact speed threshold y Spray speed threshold ajustan las salpicaduras.
La entrada usa la parte inferior del collider, velocidad relativa al agua
y un margen de salida para evitar repetir estallidos al rozar una ola.
Agregar WaterFoamContact al renderer para espuma de contacto alrededor del
objeto. Shape=Auto detecta las primitivas; DepthOnly usa la profundidad real
para mallas propias. Elegir una forma explicita solo si coincide con la malla.
Prefabs reutilizables: FloatingCrate, FloatingBuoy y FloatingRaft en Demo/.

RENDIMIENTO
La flotacion muestrea cinco puntos analiticos por paso de fisica.
El agua usa una malla, un pase de superficie y un pase submarino condicional.
24 eventos como maximo por superficie, compartidos por impactos y segmentos
de estela; buffer fijo reciclado, con caducidad (4 segundos en la demo).
Wake spread controla la apertura lateral. Las entradas conservan direccion,
velocidad, ancho y longitud; la espuma pierde cobertura con la edad usando
el mismo lookup del agua, hasta separarse en pequenos parches y desaparecer.
Ondas, normales y espuma de estela se evalúan en GPU dentro de una region
acotada; se descarta mar abierto y los eventos alejados del punto dibujado.
CPU y GPU comparten la misma funcion de altura, incluidas las interacciones.
No se generan particulas, objetos ni mallas por cada evento de estela.
Las salpicaduras usan un unico ParticleSystem compartido por superficie:
128 gotas vivas como maximo, 64 emisiones por frame y distancia limite 55 m.
Vida de menos de un segundo; enfriamiento por objeto y spray cada 0.12 s.
El shader dibuja gotas sin texturas y las recorta al volver a la superficie.
No hay consultas fisicas por particula, luces, sombras ni trails adicionales.
Los 16 contactos de espuma mas cercanos tambien tienen descarte espacial.
Un radio conservador solo descarta trabajo; no se dibuja como espuma.
Matrices y limites se envian en buffers fijos; sin texturas, raycasts,
particulas ni pases adicionales. Ambos shaders comparten WaterContacts.hlsl.
Causticas y espuma comparten una textura periodica de 256px con mipmaps.
El lavado de orilla reutiliza profundidad y lookup: una lectura adicional
solo cerca del borde, sin particulas, mallas de espuma ni pases nuevos.
Las causticas conservan dos lecturas del lookup y el pase submarino existente.
Los halos y el supersampling se calculan solo al hornearlos en el editor;
no se generan ruido, texturas ni particulas adicionales durante el juego.
La reflexion del entorno usa una probe precalculada; el look toon evita GGX.
Una evaluacion amplia de ruido con gradiente y un hash por celda generan
los acentos ilustrados, sin texturas ni pases adicionales. La forma de los
destellos se filtra segun el tamano de pixel en mundo. Se conservan las
mismas ondas fisicas, flotacion, estelas, salpicaduras y vista submarina.
No se midieron FPS en hardware movil: PC/Forward+ y Mobile/Forward se
comprueban como perfiles del editor con Metal.

LIMITES
Es una aproximacion para juego, no una simulacion hidrodinamica completa.
Mantener el agua horizontal y a escala 1; dimensionarla mediante Size.
Evitar superponer volumenes. Las estelas mas antiguas se reciclan si se
alcanza el limite. Las primitivas usan un campo analitico; el detalle facetado
puede diferir unos centimetros del contorno ideal. Las mallas propias usan
profundidad y no generan un contorno analitico completo fuera de su proyeccion.
Los reflejos de objetos dinamicos y la refraccion de transparencias no se
actualizan en tiempo real. Recalcular la probe si cambia el entorno estatico.
En un renderer nuevo agregar UnderwaterRendererFeature con Underwater.shader
asignado y WaterPatterns.png en Water Pattern; habilitar profundidad/color.

HERRAMIENTAS
Tools > Water > Validate contact geometry verifica intersecciones de las mallas
con el agua, escalas/rotaciones y padres transformados; captura Shore rockTest
a dos tiempos, desde arriba y de costado, en PC/Mobile y ambos shaders.
Resultados: Logs/WaterValidation/ContactRegression/.
Tools > Water > Apply illustrated surface style: aplica los tres controles
del estilo ilustrado sin modificar colores, oleaje ni objetos de la escena.
Capture illustrated surface style: compara bordes/destellos con versiones
desactivadas y captura costa/superficie en PC y Mobile (Logs/WaterValidation/Illustrated).
Tools > Water > Apply toon and floating demo: aplica el estilo y los ejemplos.
Tools > Water > Install toon splashes: agrega el pool a una demo existente.
Tools > Water > Create demo scene: reconstruye la demo completa.
Tools > Water > Generate caustics and foam pattern: genera el lookup compartido.
Tools > Water > Rebake environment reflections: actualiza la probe.
Tools > Water > Capture reflection views: captura cerca, lejos y a ras del
agua en dos tiempos para ambos perfiles; restaura la camara al terminar.
Tools > Water > Capture reflection motion: guarda 48 frames a 24 fps con
camara fija para revisar la deformacion de los destellos; restaura el estado.
Tools > Water > Capture shoreline wash: compara espuma activa/desactivada
en cuatro fases y ambos perfiles, y captura un ciclo de ola (48 frames/6 fps).
Tools > Water > Capture caustic motion: captura 48 frames a 24 fps del fondo
con camara fija en el perfil PC; restaura la calidad y la camara al terminar.
Tools > Water > Validate and capture demo: shaders y comparaciones visuales de
causticas, espuma, inmersion y ondas, incluido limite/caducidad de eventos.
Tools > Water > Validate flotation and wakes in Play: ejecuta 12 segundos de
fisica, verifica estabilidad y estelas, y mide balanceo vertical, inclinacion
y deriva de la caja pasiva tras asentarse. Vuelve al editor al terminar.
Tools > Water > Validate toon splashes in Play: prueba una caida, proa rapida,
parada y estres de 20 impactos; compara imagenes con/sin gotas y comprueba
limites, ausencia de emisiones en calma y caducidad. Vuelve al editor.
Resultados y capturas: Logs/WaterValidation/.
