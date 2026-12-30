import { Routes } from '@angular/router';
import { adminGuard, authGuard } from './core/guards';

export const routes: Routes = [
  { path: 'sign-in', loadComponent: () => import('./pages/sign-in.component').then((m) => m.SignInComponent), title: 'Sign in' },
  {
    path: '',
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'questions' },
      { path: 'questions', loadComponent: () => import('./pages/question-list.component').then((m) => m.QuestionListComponent), title: 'Questions' },
      { path: 'questions/new', loadComponent: () => import('./pages/question-editor.component').then((m) => m.QuestionEditorComponent), title: 'New question' },
      { path: 'questions/:id', loadComponent: () => import('./pages/question-editor.component').then((m) => m.QuestionEditorComponent), title: 'Edit question' },
      { path: 'review', loadComponent: () => import('./pages/review-queue.component').then((m) => m.ReviewQueueComponent), title: 'Review queue' },
      { path: 'reports', loadComponent: () => import('./pages/report-inbox.component').then((m) => m.ReportInboxComponent), title: 'Reports' },
      { path: 'glossary', loadComponent: () => import('./pages/glossary.component').then((m) => m.GlossaryComponent), title: 'Glossary' },
      { path: 'categories', loadComponent: () => import('./pages/categories.component').then((m) => m.CategoriesComponent), title: 'Categories' },
      { path: 'media', loadComponent: () => import('./pages/media-library.component').then((m) => m.MediaLibraryComponent), title: 'Media library' },
      { path: 'media/rights-review', loadComponent: () => import('./pages/rights-review.component').then((m) => m.RightsReviewComponent), title: 'Rights review' },
      { path: 'releases', loadComponent: () => import('./pages/releases.component').then((m) => m.ReleasesComponent), title: 'Releases' },
      { path: 'admin', canActivate: [adminGuard], loadComponent: () => import('./pages/admin.component').then((m) => m.AdminComponent), title: 'Staff accounts' },
    ],
  },
  { path: '**', redirectTo: '' },
];
