"use client";

import { useEffect, useState } from "react";
import { obtenerMetricas } from "@/lib/api";
import type { MetricasAgente } from "@/lib/types";
import { BadgeSemaforo, tituloDesdeEnum } from "@/lib/ui";

const ETIQUETAS_KRI: Record<string, string> = {
  tasa_baja_confianza: "Tasa de confianza baja",
  tasa_fallback: "Tasa de degradación a fallback",
  tasa_revision_humana: "Tasa de revisión humana",
  latencia_p95_ms: "Latencia p95 (ms)",
};

export default function MetricasPage() {
  const [datos, setDatos] = useState<MetricasAgente | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    obtenerMetricas()
      .then(setDatos)
      .catch(() =>
        setError(
          "No se pudo conectar con el agente (¿está corriendo `make up`? el panel lee " +
            "directamente de argos-agent:8000/metrics, no de la API .NET).",
        ),
      );
  }, []);

  return (
    <main className="contenedor">
      <h1>Panel de KRIs del agente</h1>
      <p className="subtitulo">
        Indicadores de riesgo en la logica de un marco de apetito de riesgo: no
        basta con que el agente responda, tiene que responder dentro de umbrales
        acordados.
      </p>

      {error && <div className="error">{error}</div>}

      {!error && !datos && <p className="vacio">Cargando…</p>}

      {datos && datos.n === 0 && (
        <div className="panel vacio">{datos.mensaje ?? "Sin tráfico todavía."}</div>
      )}

      {datos && datos.n > 0 && datos.kris && (
        <>
          <div className="panel">
            <h2>KRIs ({datos.n} análisis en la ventana)</h2>
            <table>
              <thead>
                <tr>
                  <th>Indicador</th>
                  <th>Valor</th>
                  <th>Estado</th>
                </tr>
              </thead>
              <tbody>
                {Object.entries(datos.kris).map(([clave, kri]) => (
                  <tr key={clave}>
                    <td>{ETIQUETAS_KRI[clave] ?? clave}</td>
                    <td>
                      {clave.endsWith("_ms")
                        ? kri.valor
                        : `${(kri.valor * 100).toFixed(1)}%`}
                    </td>
                    <td>
                      <BadgeSemaforo estado={kri.estado} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          {datos.distribucion_animo && (
            <div className="panel">
              <h2>Distribución de ánimo</h2>
              <table>
                <tbody>
                  {Object.entries(datos.distribucion_animo)
                    .sort((a, b) => b[1] - a[1])
                    .map(([animo, proporcion]) => (
                      <tr key={animo}>
                        <td>{tituloDesdeEnum(animo)}</td>
                        <td>{(proporcion * 100).toFixed(1)}%</td>
                      </tr>
                    ))}
                </tbody>
              </table>
            </div>
          )}

          {typeof datos.tokens_promedio === "number" && (
            <div className="panel">
              <h2>Costo</h2>
              <p style={{ margin: 0 }}>
                {datos.tokens_promedio.toFixed(1)} tokens promedio por análisis.
              </p>
            </div>
          )}
        </>
      )}
    </main>
  );
}
