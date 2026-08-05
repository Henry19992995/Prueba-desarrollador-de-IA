// Refleja exactamente los DTOs de api-dotnet/Argos.Api/Endpoints/TicketEndpoints.cs.
// Si el backend cambia un campo, este archivo es el primer lugar a tocar.

export interface AnalisisDto {
  estadoAnimo: string;
  animoEvidencia: string;
  impacto: string;
  impactoEvidencia: string;
  tipoIncidente: string;
  tipoEvidencia: string;
  prioridadSugerida: string;
  prioridadRegla: string;
  requiereRevision: boolean;
  notificarLider: boolean;
  resumenEjecutivo: string;
  respuestaSugerida: string;
  confianzaMin: number;
  origen: string;
  version: number;
}

export interface TicketDto {
  id: string;
  numero: string;
  clienteNombre: string;
  clienteEmail: string;
  empresa: string;
  asunto: string;
  descripcion: string;
  estado: string;
  creadoEn: string;
  analisisVigente: AnalisisDto | null;
}

export interface RegistrarTicketPayload {
  clienteNombre: string;
  clienteEmail: string;
  empresa: string;
  asunto: string;
  descripcion: string;
}

export interface RegistrarTicketResult {
  id: string;
  numero: string;
}

// Refleja agent/main.py, endpoint /metrics.
export interface Kri {
  valor: number;
  estado: "VERDE" | "AMBAR" | "ROJO";
}

export interface MetricasAgente {
  n: number;
  mensaje?: string;
  kris?: {
    tasa_baja_confianza: Kri;
    tasa_fallback: Kri;
    tasa_revision_humana: Kri;
    latencia_p95_ms: Kri;
  };
  distribucion_animo?: Record<string, number>;
  tokens_promedio?: number;
}
