SKYTOONS — CIELO Y CLIMA TOON (Unity 6 / URP 17)

Abrir Assets/Scenes/SkyToons.unity y pulsar Play.
1: Soleado. 2: Nublado. 3: Gris. 4: Lluvia.
Los botones cambian de clima con una transicion de tres segundos.
WASD: mover camara; Q/E: bajar/subir; click derecho: mirar;
Shift: acelerar; R: reiniciar. La demo del agua queda en WaterToon.unity.

CONTROL CENTRAL DEL CIELO
Seleccionar "SkyToons / select weather here" en la jerarquia.
El inspector permite elegir el clima y editar el preset activo:
- Grupos visibles: fraccion de las formaciones disponibles. Cero deja el
  cielo vacio; uno muestra todos los grupos. Retira grupos, no todos sus bordes.
- Tamano del cuerpo, altura de la capa, espesor vertical y escala espacial.
  Tamano expande/contrae el cuerpo; escala cambia tambien las separaciones.
- Intensidad y velocidad de deformacion, independientes del viento X/Z (m/s).
  Velocidad cero congela la forma actual durante Play; el viento puede seguir.
- Cobertura/union de las masas, densidad/opacidad, contorno y contraste.
- Colores del cielo y las nubes, sol, direccion e intensidad de luz,
  ambiente, niebla y cantidad de lluvia.
Los cambios del preset se guardan en su asset. Los materiales generados son
configurados desde esos presets; usar este inspector para editar el clima.
En Play hay cuatro multiplicadores en la escena y en "Ajustes del cielo":
cantidad, tamano, desplazamiento y deformacion. No modifican los presets.
Los relojes de desplazamiento y deformacion se integran por separado:
cambiar una velocidad no recalcula la posicion desde el tiempo total.

DISTRIBUCION Y FORMAS
El apartado "Distribucion compartida / regenerar" controla semilla, numero
exacto de grupos disponibles (1-40) y separacion minima. Estos tres valores
requieren pulsar "Regenerar distribucion de nubes", fuera de Play. El resto
de los controles es inmediato. Si no entran todos, reducir cantidad o
separacion; el volumen anterior se conserva cuando la distribucion falla.
La distribucion se comparte entre climas. Por defecto hay 24 grupos en un
area de 800 x 800 m, sin cuadricula y con separacion incluso en sus bordes.
El patron sigue siendo periodico, pero su repeticion queda mas alejada.
Cada grupo tiene un eje curvo de lobulos alargados y ramas asimetricas
conectadas, con orientaciones, proporciones y alturas variadas. Dos
perturbaciones horneadas rompen la regularidad de sus contornos.
Una deformacion espacial continua y acotada anima los lobulos sin convertir
el movimiento en una traslacion rigida. Conserva los huecos con los valores
iniciales. Coberturas o tamanos altos pueden unir masas deliberadamente.
Las normales se corrigen con la derivada analitica de esa deformacion para
que la luz siga su volumen. No usa otra simulacion ni un segundo volumen.

RENDIMIENTO Y LIMITES
Un solo pase de skybox, solo sobre el fondo visible. Textura 3D RGBA32 de
128 x 64 x 128 (4.57 MiB con mipmaps), horneada en el editor: distancia
firmada en R y normales filtradas en GBA. Una pequena textura R8 de 128 x 128
(16 KiB) selecciona grupos; solo se consulta al reducir la cantidad visible.
El recorrido salta espacio vacio y termina al encontrar una nube, con un
maximo de 48 pasos PC / 24 Mobile. Cuatro refinamientos estabilizan el borde;
una consulta adicional de normales sombrea solo los pixeles que tocan nubes.
La deformacion agrega operaciones aritmeticas, sin mas consultas al volumen
ni buffers temporales. Se acota el paso con la derivada de la deformacion.
No hay recorrido secundario para sombras. Es una aproximacion de volumen
por su primera envolvente; no simula dispersion fisica ni acumulacion interior.
Las uniones conservan opacidad para no abrir lineas entre lobulos.
Mobile reduce tambien la distancia visible. No se midieron FPS en hardware
movil; los perfiles se validan en Metal dentro del editor.
Lluvia: un ParticleSystem reutilizado, maximo 1200 gotas, vida 1.3 s;
emision reducida en Mobile, sin colisiones, sombras ni trails individuales.
El terreno y bosque de ejemplo son dos mallas combinadas. Una sola capa de
nubes; no proyecta sombras sobre objetos ni actualiza reflejos por frame.
La camara vuela libremente sin colisiones con el suelo.

HERRAMIENTAS Y VALIDACION
Tools > Sky Toons > Create demo scene reconstruye escena y presets.
Install sky controls migra los parametros anteriores y regenera el volumen.
Rebake cloud volume actualiza las texturas sin reconstruir la escena.
Validate and capture compila shaders y captura los cuatro climas PC/Mobile,
compara nubes con cielo vacio, verifica viento y sombras y revisa otros angulos.
Tambien verifica evolucion con viento detenido, congelacion, velocidad doble,
continuidad temporal y controles de cantidad/tamano.
Validate weather in Play comprueba transiciones, aislamiento de materiales,
presupuesto/caducidad de lluvia, multiplicadores y relojes independientes.
Resultados y capturas: Logs/SkyValidation/ (excluido de Git).
