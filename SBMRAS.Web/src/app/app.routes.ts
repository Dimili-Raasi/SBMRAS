import { Routes } from '@angular/router';

import { authGuard } from './core/guards/auth.guard';
import { permissionGuard } from './core/guards/permission.guard';
import { AppShell } from './shell/app-shell';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/auth/login').then((m) => m.Login) },
  {
    path: '',
    component: AppShell,
    children: [
      { path: '', loadComponent: () => import('./features/public/landing/landing').then((m) => m.Landing) },
      { path: 'find-blood', loadComponent: () => import('./features/public/find-blood/find-blood').then((m) => m.FindBlood) },
      { path: 'find-resources', loadComponent: () => import('./features/public/find-resources/find-resources').then((m) => m.FindResources) },
      { path: 'directory', loadComponent: () => import('./features/public/directory/directory').then((m) => m.Directory) },
      { path: 'chat', loadComponent: () => import('./features/ai-chat/ai-chat').then((m) => m.AiChat) },
      { path: 'forbidden', loadComponent: () => import('./features/auth/forbidden').then((m) => m.Forbidden) },
      { path: 'dashboard', loadComponent: () => import('./features/insights/dashboard/dashboard').then((m) => m.Dashboard), canActivate: [authGuard, permissionGuard], data: { permission: 'dashboard.view' } },
      { path: 'facilities', loadComponent: () => import('./features/facilities/facility-list').then((m) => m.FacilityList), canActivate: [authGuard, permissionGuard], data: { permission: 'facilities.view' } },
      { path: 'resource-inventory', loadComponent: () => import('./features/inventory/resource-inventory').then((m) => m.ResourceInventory), canActivate: [authGuard, permissionGuard], data: { permission: 'resources.manage' } },
      { path: 'blood-stock', loadComponent: () => import('./features/inventory/blood-stock').then((m) => m.BloodStock), canActivate: [authGuard, permissionGuard], data: { permission: 'bloodstock.manage' } },
      { path: 'profile', loadComponent: () => import('./features/auth/profile').then((m) => m.Profile), canActivate: [authGuard] },
      { path: 'admin/users', loadComponent: () => import('./features/admin/users/admin-users').then((m) => m.AdminUsers), canActivate: [authGuard, permissionGuard], data: { permission: 'users.manage' } },
      { path: 'admin/roles', loadComponent: () => import('./features/admin/roles/admin-roles').then((m) => m.AdminRoles), canActivate: [authGuard, permissionGuard], data: { permission: 'roles.manage' } },
      { path: '**', loadComponent: () => import('./features/auth/not-found').then((m) => m.NotFound) },
    ],
  },
  { path: '**', loadComponent: () => import('./features/auth/not-found').then((m) => m.NotFound) },
];
