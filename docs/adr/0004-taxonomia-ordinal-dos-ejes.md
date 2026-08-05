# ADR-0004 · Taxonomia ordinal de dos ejes: animo (0-5) e impacto (0-3)

**Estado:** aceptado

## Contexto
El enunciado pide una taxonomia de estados de animo "consistente, util para un proceso real de soporte y documentada", con libertad para elegir las categorias y justificarlas tecnicamente. Habia que decidir tres cosas independientes: cuantos niveles, si son categoricos u ordinales, y si el animo por si solo alcanza para priorizar.

## Decision
1. **Animo es ordinal, de 6 niveles:** `SATISFECHO(0) < NEUTRAL(1) < PREOCUPADO(2) < MOLESTO(3) < FRUSTRADO(4) < CRITICO(5)`.
2. **Impacto es un eje independiente, ordinal, de 4 niveles:** `I0_NULO(0) < I1_BAJO(1) < I2_MEDIO(2) < I3_ALTO(3)`.
3. **La prioridad es funcion de los dos ejes**, nunca del animo solo (ver ADR-0003 para el mecanismo).

## Justificacion

### Por que ordinal y no categorico
Con categorias sin orden ("contento", "molesto", "confundido"...), confundir "satisfecho" con "critico" pesa lo mismo que confundir "satisfecho" con "neutral" — ambos cuentan como un simple acierto/error binario. Eso es la metrica equivocada para este dominio: el costo real de un error crece con la distancia. Ordinal permite medir **MAE (error absoluto medio) sobre la escala**, que es la metrica que realmente le importa al negocio (ver `eval/run_eval.py`, campo `animo_mae`) y que una accuracy simple no captura.

### Por que 6 niveles y no menos
Con 3 niveles (positivo/neutral/negativo) se pierde la distincion operativa mas importante para un analista: la diferencia entre "molesto una vez" (`MOLESTO`) y "frustrado por repeticion" (`FRUSTRADO`) es la diferencia entre una disculpa y una escalada con el lider de cuenta. Con 6 niveles, cada frontera tiene una regla de desempate explicita y documentada en codigo (`agent/argos/taxonomy.py`, `ANIMO_DESEMPATE`), no dejada a la interpretacion libre del modelo:

- `MOLESTO` vs `FRUSTRADO`: exige evidencia textual de repeticion o insatisfaccion acumulada, no solo un tono mas fuerte.
- `FRUSTRADO` vs `CRITICO`: exige una amenaza concreta (cancelar, demandar, escalar) o una perdida economica cuantificada, no la intensidad del texto.

Mas de 6 niveles se descarto por costo de calibracion: cada nivel adicional exige mas ejemplos en el golden dataset y mas texto de definicion en el prompt, con retornos decrecientes para un caso de uso de triaje (no de analisis de sentimiento fino).

### Por que dos ejes y no uno
Esta es la decision mas importante del ADR. Un cliente puede estar tranquilo con un problema catastrofico (200 usuarios sin poder trabajar, reportado con cortesia) o furioso por algo trivial (un boton que cambio de lugar). Si la prioridad dependiera solo del animo, el primer caso terminaria subpriorizado y el segundo sobrepriorizado — exactamente el patron que hoy produce un analista humano cansado, que reacciona al volumen del reclamo en vez de medir el dano real. Separar "como se siente el cliente" de "que tan grave es el problema" es lo que permite que la prioridad la decida el impacto cuando el impacto es alto, sin importar el tono (ver `MATRIZ_PRIORIDAD` en `taxonomy.py`, donde toda la fila `I3_ALTO` es `P1` para los 6 niveles de animo).

## Consecuencias
**A favor:** la taxonomia es auditable (cada campo tiene una definicion operativa, no una etiqueta suelta), medible con metricas ordinales, y resistente al sesgo de "el que grita mas fuerte se atiende primero".

**En contra:** dos ejes son mas caros de calibrar que uno (24 celdas en vez de 6), y el prompt es mas largo porque debe explicar ambos ejes y sus reglas de desempate. Se acepta el costo porque es exactamente donde esta el valor: un clasificador de un solo eje es mas simple pero produce el error de negocio que esta taxonomia existe para evitar.

## Alternativas descartadas
**Taxonomia categorica simple (positivo/neutral/negativo).** Descartada: no permite MAE ordinal ni distingue fronteras operativas relevantes (ver arriba).

**Un unico eje "urgencia" que mezcle tono e impacto en un solo numero.** Descartada: es exactamente el problema que el negocio pidio resolver (ver seccion 2 del enunciado: "interpretar el tono... determinar una prioridad" como pasos separados). Mezclar ambos en un numero opaco vuelve a introducir el sesgo de "volumen de queja" y hace que la razon de una prioridad deje de ser explicable en terminos de negocio.
