export type Amount = number | string;
export type Session = { authenticated: boolean; role?: string; userName?: string; csrfToken: string };
export type VehicleRow = { stockId: string; status: string; make?: string; model?: string };
export type ExchangeRate = { currency: string; rateDate: string; unitsPerUsd: Amount; source: string };
export type Cost = { id: string; category: string; amount: Amount; currency: string; rateDate: string; rateSource: string; unitsPerUsd: Amount; amountUsd: Amount };
export type Card = VehicleRow & {
  purchaseAmount?: Amount; purchaseCurrency?: string; purchaseUsd?: Amount; costs?: Cost[]; reservationExpiresUtc?: string;
  landedCostUsd?: Amount; saleCount: number; paidUsd?: Amount; balanceDueUsd?: Amount;
  sale: null | { amountUsd: Amount; grossProfitUsd?: Amount };
};

export class ApiError extends Error {
  constructor(readonly status: number, message: string, readonly code?: string, readonly payload?: unknown) { super(message); }
}

async function requestResponse(path: string, csrf?: string, body?: object, signal?: AbortSignal, accept="application/json"): Promise<Response> {
  let response: Response;
  try {
    response = await fetch("/api/v1" + path, {method:body ? "POST" : "GET", credentials:"same-origin", cache:"no-store", signal,
      headers:body ? {"Content-Type":"application/json","X-CSRF-TOKEN":csrf || ""} : {Accept:accept},
      body:body ? JSON.stringify(body) : undefined});
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new ApiError(0, "");
  }
  if (!response.ok) {
    const problem = await response.json().catch(() => ({}));
    throw new ApiError(response.status, problem?.detail || problem?.title || "", problem?.code, problem);
  }
  return response;
}

export async function request<T>(path: string, csrf?: string, body?: object, signal?: AbortSignal): Promise<T> {
  const response = await requestResponse(path, csrf, body, signal);
  return response.json();
}

export async function command(path: string, csrf: string | undefined, body: object): Promise<void> {
  await requestResponse(path, csrf, body);
}
export async function downloadCsv(path: string, signal: AbortSignal): Promise<Blob> {
  return (await requestResponse(path, undefined, undefined, signal, "text/csv")).blob();
}
export const vehiclePath = (stockId: string) => "/vehicles/" + encodeURIComponent(stockId);
