FeatureScript 1247;
import(path : "onshape/std/geometry.fs", version : "1247.0");
import(path : "139ec68467e4fad60d386794", version : "9ef218a32c10194a4a6e6aa6");

IconNamespace::import(path : "2e91fb2ee25e59061a00a899", version : "46e19e98035167875add8a19");

annotation { "Feature Type Name" : "Extrude Individual", "Icon" : IconNamespace::BLOB_DATA, "Feature Type Description": "Extrude adjacent regions without combining them into a single body." }
export const extrudeIndividual = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Sketch Regions", "Filter" : EntityType.FACE && SketchObject.YES }
        definition.sketchRegions is Query;
        annotation { "Name" : "End Type" }
        definition.endType is EndType;
        if (definition.endType == EndType.BLIND || definition.endType == EndType.SYMMETRIC)
        {
            annotation { "Name" : "Extrude Depth" }
            isLength(definition.depth, LENGTH_BOUNDS);
        }
        else
        {
            annotation { "Name" : "End", "Filter" : EntityType.BODY || EntityType.FACE, "MaxNumberOfPicks" : 1 }
            definition.endQuery is Query;
        }
        annotation { "Name" : "Reverse Direction", "UIHint" : "OPPOSITE_DIRECTION" }
        definition.flip is boolean;

    }
    {
        var realBound;
        var realEndType;
        if (definition.endType == EndType.UP_TO)
        {
            realBound = qNthElement(definition.endQuery, 0);
            if (size(evaluateQuery(context, qEntityFilter(realBound, EntityType.BODY))) == 1)
            {
                realEndType = BoundingType.UP_TO_BODY;
            }
            else if (size(evaluateQuery(context, qEntityFilter(realBound, EntityType.FACE))) == 1)
            {
                realEndType = BoundingType.UP_TO_FACE;
            }
        }
        forEachEntity(context, id, definition.sketchRegions, function(region is Query, id is Id)
        {
            var plane = evPlane(context, {
                    "face" : region
                });
            var direction = plane.normal;

            if (definition.endType == EndType.UP_TO)
            {
                opExtrude(context, id+"extrude", {
                            "entities" : region,
                            "direction" : direction,
                            "endBound" : realEndType,
                            "endBoundEntity" : realBound
                        });
            }
            else
            {
                var depth = definition.depth;
                if (definition.endType == EndType.SYMMETRIC)
                {
                    depth /= 2;
                }
                if (definition.flip)
                {
                    direction *= -1;
                }
                opExtrude(context, id + "extrude", {
                            "entities" : region,
                            "direction" : direction,
                            "endBound" : BoundingType.BLIND,
                            "endDepth" : depth
                        });
                if (definition.endType == EndType.SYMMETRIC)
                {
                    opExtrude(context, id + "extrudeRev", {
                                "entities" : region,
                                "direction" : -direction,
                                "endBound" : BoundingType.BLIND,
                                "endDepth" : depth
                            });
                    opBoolean(context, id + "boolean", {
                                "tools" : qUnion([qCreatedBy(id + "extrude", EntityType.BODY), qCreatedBy(id + "extrudeRev", EntityType.BODY)]),
                                "operationType" : BooleanOperationType.UNION
                            });
                }
            }
        });
    });

export enum EndType
{
    annotation { "Name" : "Blind" }
    BLIND,
    annotation { "Name" : "Symmetric" }
    SYMMETRIC,
    annotation { "Name" : "Up To Face/Body" }
    UP_TO
}
