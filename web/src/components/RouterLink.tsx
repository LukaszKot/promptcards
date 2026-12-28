import { forwardRef } from 'react'
import { NavLink, type NavLinkProps } from 'react-router'

const RouterLink = forwardRef<
  HTMLAnchorElement,
  Omit<NavLinkProps, 'to'> & { href: NavLinkProps['to'] }
>(({ href, ...props }, ref) => <NavLink ref={ref} to={href} {...props} />)

export default RouterLink
