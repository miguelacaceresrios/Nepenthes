import type { InputHTMLAttributes, ReactNode, Ref, SelectHTMLAttributes, TextareaHTMLAttributes } from 'react';
import { useId } from 'react';
import { cn } from '@/lib/cn';

const CONTROL =
  'block w-full rounded-lg border-0 bg-white px-3 text-sm text-stone-900 shadow-xs ring-1 ring-inset ring-stone-300 ' +
  'placeholder:text-stone-400 focus:ring-2 focus:ring-brand-500 focus:outline-none disabled:bg-stone-100 disabled:text-stone-500';

interface FieldProps {
  label: string;
  error?: string;
  hint?: string;
  required?: boolean;
  className?: string;
  children: (id: string, describedBy: string | undefined) => ReactNode;
}

export function Field({ label, error, hint, required, className, children }: FieldProps) {
  const id = useId();
  const messageId = `${id}-message`;

  return (
    <div className={cn('space-y-1.5', className)}>
      <label htmlFor={id} className="block text-sm font-medium text-stone-700">
        {label}
        {required && <span className="ml-0.5 text-red-600">*</span>}
      </label>
      {children(id, error || hint ? messageId : undefined)}
      {error ? (
        <p id={messageId} className="text-xs text-red-700" role="alert">
          {error}
        </p>
      ) : (
        hint && (
          <p id={messageId} className="text-xs text-stone-500">
            {hint}
          </p>
        )
      )}
    </div>
  );
}

type InputProps = InputHTMLAttributes<HTMLInputElement> & { ref?: Ref<HTMLInputElement>; invalid?: boolean };

export function Input({ className, invalid, ...props }: InputProps) {
  return <input className={cn(CONTROL, 'h-10', invalid && 'ring-red-500', className)} aria-invalid={invalid || undefined} {...props} />;
}

type SelectProps = SelectHTMLAttributes<HTMLSelectElement> & { ref?: Ref<HTMLSelectElement>; invalid?: boolean };

export function Select({ className, invalid, children, ...props }: SelectProps) {
  return (
    <select className={cn(CONTROL, 'h-10 pr-8', invalid && 'ring-red-500', className)} aria-invalid={invalid || undefined} {...props}>
      {children}
    </select>
  );
}

type TextareaProps = TextareaHTMLAttributes<HTMLTextAreaElement> & { ref?: Ref<HTMLTextAreaElement>; invalid?: boolean };

export function Textarea({ className, invalid, ...props }: TextareaProps) {
  return <textarea className={cn(CONTROL, 'py-2', invalid && 'ring-red-500', className)} aria-invalid={invalid || undefined} {...props} />;
}

interface CheckboxProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string;
  ref?: Ref<HTMLInputElement>;
}

export function Checkbox({ label, className, ...props }: CheckboxProps) {
  return (
    <label className={cn('inline-flex cursor-pointer items-center gap-2 text-sm text-stone-700 select-none', className)}>
      <input type="checkbox" className="size-4 rounded border-stone-300 accent-brand-600" {...props} />
      {label}
    </label>
  );
}

export function FormError({ message }: { message?: string | null }) {
  if (!message) return null;
  return (
    <div className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800 ring-1 ring-red-200" role="alert">
      {message}
    </div>
  );
}
