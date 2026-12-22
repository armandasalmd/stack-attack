import { Toast } from '@base-ui/react/toast'
import { LoaderCircle, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'

/**
 * Raises toasts from anywhere, also outside React (the socket client):
 * `toastManager.add({ title })`. Adding with an existing `id` updates that toast in place, and
 * `timeout: 0` keeps a toast until it is closed. `type: 'loading'` adds a spinner. Needs one
 * <Toaster /> on the page.
 */
export const toastManager = Toast.createToastManager()

/** Shows the toasts at the bottom right. Mounted once, in App. */
export function Toaster() {
  return (
    <Toast.Provider toastManager={toastManager}>
      <Toast.Portal>
        <Toast.Viewport className="fixed right-4 bottom-4 z-10 flex w-[calc(100vw-2rem)] flex-col-reverse gap-3 sm:w-90">
          <ToastList />
        </Toast.Viewport>
      </Toast.Portal>
    </Toast.Provider>
  )
}

function ToastList() {
  const { t } = useTranslation()
  const { toasts } = Toast.useToastManager()

  // Base UI sets the swipe variables while a toast is dragged, and data-limited on toasts over the
  // provider's limit (3), which stay mounted.
  return toasts.map((toast) => (
    <Toast.Root
      key={toast.id}
      toast={toast}
      className="translate-x-(--toast-swipe-movement-x) translate-y-(--toast-swipe-movement-y) rounded-lg border border-border bg-background text-foreground shadow-lg transition-[opacity,translate] duration-200 select-none data-ending-style:opacity-0 data-limited:hidden data-starting-style:translate-y-4 data-starting-style:opacity-0"
    >
      <Toast.Content className="flex items-center gap-3 p-3">
        {toast.type === 'loading' && (
          <LoaderCircle
            aria-hidden
            className="size-5 shrink-0 animate-spin motion-reduce:animate-none"
          />
        )}
        <div className="min-w-0 flex-1 text-sm">
          <Toast.Title className="font-semibold" />
          <Toast.Description />
        </div>
        <Toast.Close
          aria-label={t('common.close')}
          className="rounded-md p-1 outline-none hover:bg-muted focus-visible:ring-2 focus-visible:ring-ring"
        >
          <X aria-hidden className="size-4" />
        </Toast.Close>
      </Toast.Content>
    </Toast.Root>
  ))
}
