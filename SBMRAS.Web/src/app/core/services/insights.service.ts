import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import {
  DashboardActivityItem,
  DashboardCharts,
  DashboardSummary,
  DashboardWorklistItem,
} from '../models/insights.models';
import { ApiService } from './api.service';

@Injectable({ providedIn: 'root' })
export class InsightsService {
  private readonly api = inject(ApiService);

  dashboardSummary(): Observable<DashboardSummary | null> {
    return this.api.get<DashboardSummary | null>('dashboard/summary');
  }

  dashboardCharts(): Observable<DashboardCharts> {
    return this.api.get<DashboardCharts>('dashboard/charts').pipe(
      map((charts) => ({
        bloodByGroup: charts?.bloodByGroup ?? [],
        freshness: charts?.freshness ?? [],
        requestTrend: charts?.requestTrend ?? [],
        requestStatus: charts?.requestStatus ?? [],
        resourceUtilization: charts?.resourceUtilization ?? [],
        qualityByFacility: charts?.qualityByFacility ?? [],
      })),
    );
  }

  dashboardWorklist(): Observable<DashboardWorklistItem[]> {
    return this.api
      .get<DashboardWorklistItem[]>('dashboard/worklist')
      .pipe(map((items) => items ?? []));
  }

  dashboardActivity(top = 10): Observable<DashboardActivityItem[]> {
    return this.api
      .get<DashboardActivityItem[]>('dashboard/activity', { top })
      .pipe(map((items) => items ?? []));
  }
}

