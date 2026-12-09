import { useEffect } from 'react';
import { useBranchesQuery } from '@/api/queries';
import { useBranchStore } from '@/stores/branchStore';

/** The header branch; stored id is validated against the loaded list and falls back to the first branch. */
export const useCurrentBranch = () => {
  const { branchId, setBranchId } = useBranchStore();
  const query = useBranchesQuery();
  const branches = query.data;
  const branch = branches?.find((b) => b.id === branchId) ?? null;

  useEffect(() => {
    if (branches && !branch) setBranchId(branches[0]?.id ?? null);
  }, [branches, branch, setBranchId]);

  return { branch, branches, query, setBranchId };
};
