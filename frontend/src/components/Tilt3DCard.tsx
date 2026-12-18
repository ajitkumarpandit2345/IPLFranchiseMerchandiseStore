import { useRef, type CSSProperties, type ReactNode } from 'react';

interface Tilt3DCardProps {
  children: ReactNode;
  className?: string;
  style?: CSSProperties;
  as?: 'article' | 'div';
}

export function Tilt3DCard({ children, className = '', style, as = 'div' }: Tilt3DCardProps) {
  const ref = useRef<HTMLDivElement | null>(null);

  const handlePointerMove = (e: React.PointerEvent<HTMLElement>) => {
    if (e.pointerType !== 'mouse' || !ref.current) return;
    const rect = ref.current.getBoundingClientRect();
    if (rect.width === 0 || rect.height === 0) return;

    const px = (e.clientX - rect.left) / rect.width;
    const py = (e.clientY - rect.top) / rect.height;
    const ry = ((px - 0.5) * 10).toFixed(2);
    const rx = ((0.5 - py) * 10).toFixed(2);

    ref.current.style.setProperty('--rx', `${rx}deg`);
    ref.current.style.setProperty('--ry', `${ry}deg`);
    ref.current.style.setProperty('--gx', `${Math.round(px * 100)}%`);
    ref.current.style.setProperty('--gy', `${Math.round(py * 100)}%`);
  };

  const handlePointerLeave = () => {
    if (!ref.current) return;
    ref.current.style.setProperty('--rx', '0deg');
    ref.current.style.setProperty('--ry', '0deg');
    ref.current.style.setProperty('--gx', '50%');
    ref.current.style.setProperty('--gy', '50%');
  };

  const Tag = as;

  return (
    <Tag
      ref={ref as never}
      className={`tilt-3d-card ${className}`.trim()}
      style={style}
      onPointerMove={handlePointerMove}
      onPointerLeave={handlePointerLeave}
    >
      <span className="tilt-glare" aria-hidden="true" />
      {children}
    </Tag>
  );
}
