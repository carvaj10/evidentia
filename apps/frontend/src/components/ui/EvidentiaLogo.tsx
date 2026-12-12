import logo3d from '../../assets/logo-evidentia-3d.webp';

interface EvidentiaLogoProps {
  variant?: '3d' | 'mark';
  className?: string;
}

export function EvidentiaLogo({ variant = '3d', className = 'h-6 w-6' }: EvidentiaLogoProps) {
  if (variant === 'mark') {
    return (
      <svg
        viewBox="0 0 32 32"
        fill="none"
        xmlns="http://www.w3.org/2000/svg"
        aria-hidden="true"
        className={`shrink-0 ${className}`}
      >
        <rect
          x="1.5"
          y="1.5"
          width="29"
          height="29"
          rx="6.5"
          stroke="currentColor"
          strokeWidth="2"
        />
        <path
          d="M11 9H23L20.8 12.2H11V9ZM8.5 12.8H11.8V19.2H8.5V12.8ZM11.8 14.4H20.4L18.4 17.6H11.8V14.4ZM11 19.8H23L20.8 23H11V19.8Z"
          fill="currentColor"
        />
      </svg>
    );
  }

  return (
    <img
      src={logo3d}
      alt=""
      aria-hidden="true"
      className={`shrink-0 object-cover select-none ${className}`}
    />
  );
}
