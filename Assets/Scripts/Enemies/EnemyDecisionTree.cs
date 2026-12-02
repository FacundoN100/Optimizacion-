public static class EnemyDecisionTree
{
    public static DecisionNode Create()
    {
        ActionNode patrol = new ActionNode(enemy => enemy.SetMode(EnemyController.Mode.Patrol));
        ActionNode pursue = new ActionNode(enemy => enemy.SetMode(EnemyController.Mode.Pursue));
        ActionNode attack = new ActionNode(enemy => enemy.SetMode(EnemyController.Mode.Attack));
        ActionNode search = new ActionNode(enemy => enemy.SetMode(EnemyController.Mode.Search));
        DecisionNode searchOrPatrol = new QuestionNode(context => context.searchTimeLeft > 0f, search, patrol);
        DecisionNode canAttack = new QuestionNode(context => context.los.CanAttack(context.self, context.player), attack, pursue);
        DecisionNode chase = new QuestionNode(context => context.los.CanBeSeen(context.self, context.player), canAttack, searchOrPatrol);

        // Pregunta nueva arriba de todo: si el jugador tiene poder, escapan.
        // Si no, el árbol sigue exactamente igual que antes.
        ActionNode flee = new ActionNode(enemy => enemy.SetMode(EnemyController.Mode.Flee));
        return new QuestionNode(context => context.power != null && context.power.IsPowered, flee, chase);
    }
}
