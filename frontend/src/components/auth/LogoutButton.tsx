import { LogOut } from 'lucide-react';
import { useState } from 'react';
import { Button } from '@/components/ui/Button';
import { api } from '@/lib/api';

export default function LogoutButton() {
  const [pending, setPending] = useState(false);

  async function logout() {
    setPending(true);
    try {
      await api.auth.logout();
    } finally {
      window.location.assign('/login');
    }
  }

  return (
    <Button variant="ghost" size="sm" onClick={logout} loading={pending} icon={<LogOut className="size-4" />} title="Cerrar sesión">
      <span className="hidden sm:inline">Salir</span>
    </Button>
  );
}
