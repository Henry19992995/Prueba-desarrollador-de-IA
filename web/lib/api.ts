import type {
  MetricasAgente,
  RegistrarTicketPayload,
  RegistrarTicketResult,
  TicketDto,
} from "./types";

// Todo el fetch corre en el navegador (paginas "use client"), nunca en
// el servidor de Next.js: evita el problema de que el contenedor `web`
// no pueda resolver "localhost:8080" del host durante un render en el
// servidor (ver next.config.mjs).
const API_URL = process.env.NEXT_PUBLIC_API_URL ?? "http://localhost:8080";
const AGENT_URL = process.env.NEXT_PUBLIC_AGENT_URL ?? "http://localhost:8000";

export class ApiError extends Error {
  constructor(public status: number, message: string) {
    super(message);
  }
}

async function json<T>(resp: Response): Promise<T> {
  if (!resp.ok) {
    const cuerpo = await resp.text().catch(() => "");
    throw new ApiError(resp.status, cuerpo || resp.statusText);
  }
  return resp.json() as Promise<T>;
}

export function listarTickets(): Promise<TicketDto[]> {
  return fetch(`${API_URL}/tickets?take=100`, { cache: "no-store" }).then((r) =>
    json<TicketDto[]>(r),
  );
}

export function obtenerTicket(id: string): Promise<TicketDto> {
  return fetch(`${API_URL}/tickets/${id}`, { cache: "no-store" }).then((r) =>
    json<TicketDto>(r),
  );
}

export function registrarTicket(
  payload: RegistrarTicketPayload,
): Promise<RegistrarTicketResult> {
  return fetch(`${API_URL}/tickets`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(payload),
  }).then((r) => json<RegistrarTicketResult>(r));
}

export function obtenerMetricas(): Promise<MetricasAgente> {
  return fetch(`${AGENT_URL}/metrics`, { cache: "no-store" }).then((r) =>
    json<MetricasAgente>(r),
  );
}
