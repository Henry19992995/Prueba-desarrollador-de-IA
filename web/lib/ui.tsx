export function BadgePrioridad({ prioridad }: { prioridad: string }) {
  const clase = `badge badge-${prioridad.toLowerCase()}`;
  return <span className={clase}>{prioridad}</span>;
}

export function BadgeSemaforo({ estado }: { estado: "VERDE" | "AMBAR" | "ROJO" }) {
  return (
    <span className={`badge badge-semaforo-${estado.toLowerCase()}`}>{estado}</span>
  );
}

export function formatearFecha(iso: string): string {
  try {
    return new Date(iso).toLocaleString("es-CO", {
      day: "2-digit",
      month: "short",
      year: "numeric",
      hour: "2-digit",
      minute: "2-digit",
    });
  } catch {
    return iso;
  }
}

// "SATISFECHO" -> "Satisfecho". Los enums llegan del backend en
// mayusculas (System.Text.Json serializa Enum.ToString()).
export function tituloDesdeEnum(valor: string): string {
  return valor.charAt(0) + valor.slice(1).toLowerCase().replaceAll("_", " ");
}
