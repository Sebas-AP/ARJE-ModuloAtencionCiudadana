import { useEffect, useState } from 'react';
import { DEFAULT_MOBILE_BREAKPOINT, isMobileWidth } from '../services/responsive';

export function useIsMobile(breakpoint: number = DEFAULT_MOBILE_BREAKPOINT): boolean {
  const [isMobile, setIsMobile] = useState(() =>
    typeof window === 'undefined' ? false : isMobileWidth(window.innerWidth, breakpoint),
  );

  useEffect(() => {
    const onResize = () => setIsMobile(isMobileWidth(window.innerWidth, breakpoint));
    window.addEventListener('resize', onResize);
    onResize();
    return () => window.removeEventListener('resize', onResize);
  }, [breakpoint]);

  return isMobile;
}
