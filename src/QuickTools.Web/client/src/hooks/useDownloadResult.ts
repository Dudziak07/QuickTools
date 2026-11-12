import { useEffect, useState } from 'react';

export interface DownloadResult {
  url: string;
  name: string;
}

export function useDownloadResult() {
  const [result, setResult] = useState<DownloadResult | null>(null);

  useEffect(() => {
    return () => {
      if (result?.url) {
        URL.revokeObjectURL(result.url);
      }
    };
  }, [result]);

  return [result, setResult] as const;
}

