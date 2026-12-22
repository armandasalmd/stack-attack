import { AlertDialog as BaseAlertDialog } from '@base-ui/react/alert-dialog'
import { Dialog as BaseDialog } from '@base-ui/react/dialog'
import type { ComponentProps } from 'react'
import { cn } from '@/lib/utils'

// Base UI supplies focus trapping, Escape, scroll lock and the ARIA wiring. Usage:
//   <Dialog open={open} onOpenChange={setOpen}>
//     <DialogContent>
//       <DialogTitle>…</DialogTitle>
//       <DialogDescription>…</DialogDescription>
//       <DialogClose render={<Button />}>…</DialogClose>
//     </DialogContent>
//   </Dialog>
export const Dialog = BaseDialog.Root
export const DialogTrigger = BaseDialog.Trigger
export const DialogClose = BaseDialog.Close

/**
 * A dialog that needs an answer: a click outside doesn't close it, and screen readers announce it at
 * once. Takes the same children as Dialog. Pass `open` without `onOpenChange` to ignore Escape too.
 */
export const AlertDialog = BaseAlertDialog.Root

/** The popup with its backdrop, centred on the screen. */
export function DialogContent({ className, ...props }: ComponentProps<typeof BaseDialog.Popup>) {
  return (
    <BaseDialog.Portal>
      {/* absolute on iOS: Safari 26+ shows content under its toolbars, which fixed can't cover. */}
      <BaseDialog.Backdrop className="fixed inset-0 min-h-dvh bg-black/50 transition-opacity duration-150 data-ending-style:opacity-0 data-starting-style:opacity-0 supports-[-webkit-touch-callout:none]:absolute" />
      <BaseDialog.Popup
        className={cn(
          'fixed top-1/2 left-1/2 flex w-96 max-w-[calc(100vw-2rem)] -translate-x-1/2 -translate-y-1/2 flex-col gap-4 rounded-xl border border-border bg-background p-6 text-foreground shadow-lg transition-[scale,opacity] duration-150 outline-none data-ending-style:scale-95 data-ending-style:opacity-0 data-starting-style:scale-95 data-starting-style:opacity-0',
          className,
        )}
        {...props}
      />
    </BaseDialog.Portal>
  )
}

export function DialogTitle({ className, ...props }: ComponentProps<typeof BaseDialog.Title>) {
  return <BaseDialog.Title className={cn('text-xl font-semibold', className)} {...props} />
}

export function DialogDescription({
  className,
  ...props
}: ComponentProps<typeof BaseDialog.Description>) {
  return <BaseDialog.Description className={cn('text-sm', className)} {...props} />
}
